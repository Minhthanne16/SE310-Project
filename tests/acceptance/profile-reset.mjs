import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';

// Run only against a disposable local stack; fixtures and captured mail remain for inspection.
assert.equal(process.env.QLKLTN_ACCEPTANCE_ISOLATED, 'yes', 'Set QLKLTN_ACCEPTANCE_ISOLATED=yes after verifying the backend DB/storage/SMTP are disposable.');
const base = process.env.QLKLTN_ACCEPTANCE_URL ?? 'http://localhost:53000';
const mail = process.env.QLKLTN_MAILPIT_URL ?? 'http://127.0.0.1:58025';
for (const address of [base, mail]) {
  assert.ok(['localhost', '127.0.0.1', '[::1]'].includes(new URL(address).hostname), 'Only loopback acceptance targets are allowed.');
}
const password = `Acceptance1-${randomUUID()}`;
let checks = 0;
function pass(name) { checks++; console.log(`PASS ${name}`); }
async function request(path, { method = 'GET', body, cookie, status = 200 } = {}) {
  const response = await fetch(`${base}/api${path}`, {
    method, headers: { ...(cookie ? { Cookie: cookie } : {}), ...(body && !(body instanceof FormData) ? { 'Content-Type': 'application/json' } : {}) },
    body: body instanceof FormData ? body : body ? JSON.stringify(body) : undefined,
    signal: AbortSignal.timeout(30000),
  });
  assert.equal(response.status, status, `${method} ${path.split('?')[0]} HTTP status`);
  return response;
}
async function json(path, options) {
  const response = await request(path, options);
  const result = await response.json();
  assert.equal(result.success, (options?.status ?? 200) < 400, `${path}: success envelope`);
  return result;
}
async function login(email, pw) {
  const response = await request('/auth/login', { method: 'POST', body: { email, password: pw } });
  const cookies = response.headers.getSetCookie();
  const header = cookies.find(value => value.startsWith('qlkltn_access='));
  assert.ok(header?.includes('httponly') || header?.includes('HttpOnly'), 'Session cookie is HttpOnly');
  return header.split(';')[0];
}
async function create(role, active = true) {
  const code = `AC${randomUUID().replaceAll('-', '').slice(0, 14)}`;
  const email = `${code.toLowerCase()}@example.test`;
  const user = (await json('/users', { method: 'POST', cookie: staff, status: 201, body: {
    userCode: code, fullName: 'Acceptance fixture', email, role,
    department: role === 'Lecturer' ? 'Acceptance' : null,
    className: role === 'Student' ? 'Acceptance' : null,
    ...(role !== 'Student' ? { password } : {}),
  } })).data;
  if (!active) await json(`/users/${user.id}/status`, { method: 'PATCH', cookie: staff, body: { isActive: false } });
  console.log(`FIXTURE ${role} ${user.id} ${email}`);
  return user;
}
function png(size = 68) {
  const bytes = Buffer.alloc(size);
  Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jWZkAAAAASUVORK5CYII=', 'base64').copy(bytes);
  return bytes;
}
async function upload(cookie, bytes, status = 200) {
  const body = new FormData();
  body.append('file', new Blob([bytes], { type: 'image/png' }), 'avatar.png');
  return (await json('/profile/avatar', { method: 'PUT', cookie, body, status })).data;
}
async function image(cookie, expected) {
  const response = await request('/profile/avatar', { cookie });
  assert.equal(response.headers.get('content-type'), 'image/png');
  assert.equal(response.headers.get('x-content-type-options'), 'nosniff');
  assert.equal(response.headers.get('cache-control'), 'private, no-cache');
  assert.deepEqual(Buffer.from(await response.arrayBuffer()), expected, 'Downloaded bytes equal uploaded bytes');
}
async function messages(email) {
  const response = await fetch(`${mail}/api/v1/search?query=${encodeURIComponent(`to:${email}`)}&limit=100`, { signal: AbortSignal.timeout(10000) });
  assert.equal(response.status, 200, 'Mailpit search is available');
  return (await response.json()).messages ?? [];
}
async function waitForMail(email, count) {
  const until = Date.now() + 10000;
  do {
    const found = await messages(email);
    if (found.length >= count) return found;
    await new Promise(resolve => setTimeout(resolve, 100));
  } while (Date.now() < until);
  assert.fail('Mailpit did not capture expected reset email within 10 seconds');
}

const staff = await login(process.env.QLKLTN_ACCEPTANCE_STAFF_EMAIL ?? 'giaovu.0001@qlkltn.local', process.env.QLKLTN_ACCEPTANCE_STAFF_PASSWORD ?? 'GVU0001');
const owner = await create('Lecturer');
const other = await create('Lecturer');
const inactive = await create('Lecturer', false);
const pending = await create('Student');
const cookie = await login(owner.email, password);
const otherCookie = await login(other.email, password);
await json('/profile', { status: 401 });
await json('/profile/avatar', { status: 401 });
const before = (await json('/profile', { cookie })).data;
const edited = (await json('/profile', { method: 'PUT', cookie, body: {
  fullName: 'Acceptance saved profile', dateOfBirth: '2000-01-02', phone: '0912 345.678', secondaryEmail: 'OTHER@EXAMPLE.TEST', role: 'AcademicAffairs', userCode: 'FORBIDDEN', email: 'forbidden@example.test',
} })).data;
assert.equal(edited.id, before.id);
assert.equal(edited.role, 'Lecturer');
assert.equal(edited.email, owner.email);
assert.equal(edited.userCode, before.userCode);
assert.equal(edited.phone, '0912345678');
assert.equal((await json('/profile', { cookie })).data.fullName, 'Acceptance saved profile');
pass('profile persists; forbidden fields ignored; phone normalized');

for (const size of [68, 2 * 1024 * 1024]) {
  const bytes = png(size);
  const profile = await upload(cookie, bytes);
  assert.match(profile.avatarUrl, /^\/api\/profile\/avatar\?v=[a-f0-9]+$/);
  assert.ok(!JSON.stringify(profile).includes('avatars/'), 'No storage object key in profile response');
  await image(cookie, bytes);
}
pass('real MinIO upload/download under and exactly at 2 MiB; private response headers');
await upload(cookie, png(2 * 1024 * 1024 + 1), 400);
await upload(cookie, Buffer.from('<script>fake image</script>'), 400);
await image(cookie, png(2 * 1024 * 1024));
await json('/profile/avatar', { cookie: otherCookie, status: 404 });
pass('over-limit/fake images preserve previous avatar; another user cannot read it');

await Promise.all([upload(cookie, png(69)), upload(cookie, png(70))]);
const racingImage = await request('/profile/avatar', { cookie });
assert.ok([69, 70].includes((await racingImage.arrayBuffer()).byteLength));
await Promise.all([upload(cookie, png(71)), json('/profile/avatar', { method: 'DELETE', cookie })]);
const final = (await json('/profile', { cookie })).data;
if (final.avatarUrl) await image(cookie, png(71));
else await json('/profile/avatar', { cookie, status: 404 });
await json('/profile/avatar', { method: 'DELETE', cookie });
await json('/profile/avatar', { method: 'DELETE', cookie });
pass('HTTP upload/upload and upload/delete finish with a readable current avatar or no avatar; delete is idempotent');

const forgot = email => json('/auth/forgot-password', { method: 'POST', body: { email } });
const neutral = await forgot(owner.email);
for (const email of [`absent-${randomUUID()}@example.test`, inactive.email, pending.email]) assert.deepEqual(await forgot(email), neutral);
await json('/auth/forgot-password', { method: 'POST', body: { email: 'invalid' }, status: 400 });
const captured = await waitForMail(owner.email, 1);
assert.equal(captured.length, 1);
const detailResponse = await fetch(`${mail}/api/v1/message/${captured[0].ID}`, { signal: AbortSignal.timeout(10000) });
assert.equal(detailResponse.status, 200);
const detail = await detailResponse.json();
const token = detail.Text.match(/#token=([A-Za-z0-9_-]+)/)?.[1];
assert.ok(token, 'Reset token is captured only from the real SMTP email');
assert.ok(detail.Text.includes('30'), 'Email states 30 minute lifetime');
const checked = (await json('/auth/reset-password/check', { method: 'POST', body: { token } })).data;
assert.equal(checked.status, 'valid');
assert.ok(Date.parse(checked.expiresAt) > Date.now() + 29 * 60000 && Date.parse(checked.expiresAt) <= Date.now() + 30 * 60000);
const cooldown = await Promise.all(Array.from({ length: 5 }, () => forgot(owner.email)));
for (const result of cooldown) assert.deepEqual(result, neutral);
// Observe asynchronous deliveries before asserting that rejected requests sent no additional mail.
await new Promise(resolve => setTimeout(resolve, 1000));
assert.equal((await messages(owner.email)).length, 1);
assert.equal((await messages(inactive.email)).length, 0);
assert.equal((await messages(pending.email)).length, 0);
pass('real SMTP capture; neutral unknown/inactive/pending/cooldown responses; concurrent cooldown sends no extra mail; 30-minute token');

const newPassword = `Reset1-${randomUUID()}`;
const outcomes = await Promise.all(Array.from({ length: 2 }, async () => {
  const response = await fetch(`${base}/api/auth/reset-password`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ token, newPassword }), signal: AbortSignal.timeout(30000) });
  return { status: response.status, body: await response.json() };
}));
assert.deepEqual(outcomes.map(x => x.status).sort(), [200, 400]);
assert.equal(outcomes.find(x => x.status === 200).body.data.status, 'completed');
assert.equal(outcomes.find(x => x.status === 400).body.data.status, 'used');
assert.equal((await json('/auth/reset-password/check', { method: 'POST', body: { token } })).data.status, 'used');
await json('/profile', { cookie, status: 401 });
await login(owner.email, newPassword);
pass('concurrent reset consumes token once; used token rejected; old session revoked; new password logs in');
console.log(`PASS ${checks}/${checks} acceptance groups. Fixtures/mail retained only in disposable stack. No tokens/passwords printed.`);
