"""E2E trên hệ thống chạy thật (compose.yaml: Postgres + MinIO + API). Chỉ dùng tài khoản mẫu và dọn đợt đã tạo ở cuối.
Chạy sau: docker compose -f app/compose.yaml up -d --build; python -X utf8 -I e2e-phan-2-luong-chinh.py. Dùng tài khoản mẫu của DataSeeder, tự xóa đợt đã tạo.
"""
import json, subprocess, sys, time, uuid, datetime, urllib.request, urllib.error

B = 'http://127.0.0.1:5290'
DB = subprocess.run(['docker', 'exec', 'app-db-1', 'sh', '-c', 'echo $POSTGRES_DB'], capture_output=True, text=True).stdout.strip()
today = (datetime.datetime.utcnow() + datetime.timedelta(hours=7)).date()
d = lambda n: (today + datetime.timedelta(days=n)).isoformat()
log = []


def sql(q):
    r = subprocess.run(['docker', 'exec', 'app-db-1', 'psql', '-U', 'se310', '-d', DB, '-At', '-c', q], capture_output=True, text=True)
    if r.returncode: raise RuntimeError(r.stderr)
    return r.stdout.strip()


def check(name, cond, extra=''):
    log.append((name, bool(cond)))
    print(('PASS ' if cond else 'FAIL ') + name + (f'  [{extra}]' if extra and not cond else ''), flush=True)
    return cond


def call(method, path, cookie=None, body=None, multipart=None):
    headers, data = {}, None
    if cookie: headers['Cookie'] = 'qlkltn_access=' + cookie
    if multipart:
        boundary = uuid.uuid4().hex
        parts = []
        for k, v in multipart.items():
            if isinstance(v, tuple):
                fname, content = v
                parts.append(f'--{boundary}\r\nContent-Disposition: form-data; name="{k}"; filename="{fname}"\r\nContent-Type: application/pdf\r\n\r\n'.encode() + content + b'\r\n')
            else:
                parts.append(f'--{boundary}\r\nContent-Disposition: form-data; name="{k}"\r\n\r\n{v}\r\n'.encode())
        data = b''.join(parts) + f'--{boundary}--\r\n'.encode()
        headers['Content-Type'] = 'multipart/form-data; boundary=' + boundary
    elif body is not None:
        data = json.dumps(body).encode(); headers['Content-Type'] = 'application/json'
    req = urllib.request.Request(B + path, data=data, method=method, headers=headers)
    try:
        resp = urllib.request.urlopen(req, timeout=60)
    except urllib.error.HTTPError as e:
        resp = e
    raw = resp.read()
    try: payload = json.loads(raw)
    except Exception: payload = raw
    return resp.status, payload, resp


def login(email, pw):
    req = urllib.request.Request(B + '/api/auth/login', data=json.dumps({'email': email, 'password': pw}).encode(), headers={'Content-Type': 'application/json'}, method='POST')
    resp = urllib.request.urlopen(req, timeout=60)
    for h in resp.headers.get_all('Set-Cookie'):
        if h.startswith('qlkltn_access='): return h.split('=', 1)[1].split(';')[0]
    raise RuntimeError('no cookie')


def logins():
    return (login('giaovu.0001@qlkltn.local', 'GVU0001'), login('gv.0001@qlkltn.local', 'GV0001'), login('sv.22520001@qlkltn.local', '22520001'))


def pdf(marker, pad=0):
    body = f'%PDF-1.7\n1 0 obj\n<< /M ({marker}) >>\nendobj\n'
    tail = '\ntrailer\n<< >>\nstartxref\n0\n%%EOF\n'
    return (body + ' ' * pad + tail).encode()


def milestone(rid, key, start, end, late=None):
    late_sql = f'"LateEndDate"=\'{late}\'' if late else '"LateEndDate"=NULL'
    sql(f'update "RoundMilestones" set "StartDate"=\'{start}\',"EndDate"=\'{end}\',{late_sql} where "RoundId"=\'{rid}\' and "Key"=\'{key}\'')


def wait_for(q, expect, seconds):
    t = time.time()
    while time.time() - t < seconds:
        if sql(q) == expect: return True
        time.sleep(10)
    return False


def wait_api():
    for _ in range(60):
        try:
            urllib.request.urlopen(B + '/api/rounds', timeout=5)
        except urllib.error.HTTPError:
            return True
        except Exception:
            time.sleep(2)
    return False


staff, lec, stu = logins()
name = 'E2E ' + uuid.uuid4().hex[:8]
s, r, _ = call('POST', '/api/rounds', staff, {'name': name, 'program': 'Văn bằng 1', 'periodLabel': 'E2E'})
rid = r['data']['id']
keys = ['topicSubmission', 'topicRegistration', 'outline', 'midterm', 'final', 'reviewSchedule', 'defenseSchedule', 'grading', 'finalize']
ms = []
for i, k in enumerate(keys):
    late = k in ('outline', 'midterm', 'final')
    ms.append({'key': k, 'startDate': d(-1 if i == 0 else i * 3), 'endDate': d(1 if i == 0 else i * 3 + 2), 'notifyAudience': 'Tất cả',
               'allowLate': True if late else None, 'lateEndDate': d(i * 3 + 3) if late else None})
check('tạo mốc đợt', call('PUT', f'/api/rounds/{rid}/milestones', staff, {'milestones': ms})[0] == 200)
call('POST', f'/api/rounds/{rid}/lecturers', staff, {'codes': ['GV0001']})
call('POST', f'/api/rounds/{rid}/students', staff, {'codes': ['22520001']})
check('mở đợt', call('POST', f'/api/rounds/{rid}/open', staff)[0] == 200)

s, r, _ = call('POST', '/api/topics', lec, {'roundId': rid, 'title': 'E2E đề tài', 'field': 'CNPM', 'description': 'Mô tả', 'requirements': 'Biết Python'})
check('GV gửi đề tài trong hạn', s in (200, 201), s)
tid = r['data']['id']
check('công bố sớm (trước hạn GV gửi) bị 409', call('POST', f'/api/rounds/{rid}/topics/publish', staff)[0] == 409)
milestone(rid, 'TopicSubmission', d(-3), d(-1))
check('GV gửi/sửa sau hạn bị chặn', call('POST', '/api/topics', lec, {'roundId': rid, 'title': 'trễ', 'field': 'CNPM', 'description': 'x'})[0] == 409)
check('công bố sau hạn GV gửi', call('POST', f'/api/rounds/{rid}/topics/publish', staff)[0] == 200)
check('GV sửa sau công bố bị chặn (chỉ xem)', call('PUT', f'/api/topics/{tid}', lec, {'title': 'sửa', 'field': 'CNPM', 'description': 'x'})[0] in (403, 409))
s, r, _ = call('POST', f'/api/topics/{tid}/registration', stu, {'memberCodes': []})
check('SV ghi danh', s == 200, s)

# Đóng đăng ký rồi chờ job tự chuyển trạng thái (không có request đọc nào kích hoạt).
milestone(rid, 'TopicRegistration', d(-3), d(-1))
print('Chờ job đóng đăng ký (tối đa 6 phút)...', flush=True)
check('job tự chuyển đề tài đã đăng ký → InProgress', wait_for(f'select "Status" from "ThesisTopics" where "Id"=\'{tid}\'', 'InProgress', 400))
check('có đúng một lịch sử đóng đăng ký', sql(f'select count(*) from "TopicHistoryEntries" where "TopicId"=\'{tid}\' and "Detail" like \'%Hết hạn đăng ký%\'') in ('1',), sql(f'select count(*) from "TopicHistoryEntries" where "TopicId"=\'{tid}\''))

# Đề cương
milestone(rid, 'Outline', d(-1), d(5), d(6))
fake = call('POST', f'/api/topics/{tid}/outline/submissions', stu, multipart={'file': ('gia.pdf', b'PK docx doi ten'), 'note': 'x'})
check('file giả PDF bị 400', fake[0] == 400, fake[0])
pad_big = 20 * 1024 * 1024
big = call('POST', f'/api/topics/{tid}/outline/submissions', stu, multipart={'file': ('lon.pdf', pdf('big', pad_big)), 'note': 'x'})
check('file vượt 20 MB bị 400', big[0] == 400, big[0])
v1 = pdf('v1')
s, r, _ = call('POST', f'/api/topics/{tid}/outline/submissions', stu, multipart={'file': ('dc.pdf', v1), 'note': 'Bản đầu'})
check('nộp đề cương v1', s == 200, (s, r))
sub1 = r['data']['submissions'][0]['id']
objs = sql("select 1")  # placeholder
n_obj = subprocess.run(['docker', 'exec', 'app-minio-1', 'sh', '-c', f'ls -R /data/qlkltn/submissions/{tid}'], capture_output=True, text=True).stdout.count('xl.meta')
check('object được lưu trong MinIO', n_obj >= 1, n_obj)
for who, label in ((stu, 'SV'), (lec, 'GV')):
    s, body, _ = call('GET', f'/api/topics/{tid}/outline/submissions/{sub1}/file', who)
    check(f'{label} tải v1 đúng byte', s == 200 and body == v1)
check('chưa đăng nhập không tải được', call('GET', f'/api/topics/{tid}/outline/submissions/{sub1}/file')[0] == 401)

subprocess.run(['docker', 'restart', 'app-api-1'], capture_output=True)
check('API khởi động lại', wait_api())
staff, lec, stu = logins()
s, body, _ = call('GET', f'/api/topics/{tid}/outline/submissions/{sub1}/file', stu)
check('sau restart v1 vẫn tải được từ MinIO', s == 200 and body == v1)

s, r, _ = call('POST', f'/api/topics/{tid}/outline/requests', lec, {'content': 'Bổ sung phạm vi'})
check('GVHD tạo yêu cầu chỉnh sửa', s in (200, 201), (s, r))
req_id = [q for q in r['data']['requests'] if q['status'] == 'open'][0]['id']
check('duyệt khi còn yêu cầu mở bị 409', call('POST', f'/api/topics/{tid}/outline/approve', lec, {'submissionId': sub1})[0] == 409)
v2 = pdf('v2')
s, r, _ = call('POST', f'/api/topics/{tid}/outline/submissions', stu, multipart={'file': ('dc2.pdf', v2), 'note': 'Đã bổ sung'})
check('nộp lại v2 giữ v1', s == 200 and len(r['data']['submissions']) == 2, s)
sub2 = r['data']['submissions'][0]['id']
check('GV đóng yêu cầu', call('POST', f'/api/topics/{tid}/outline/requests/{req_id}/resolve', lec)[0] == 200)
check('duyệt đề cương v2', call('POST', f'/api/topics/{tid}/outline/approve', lec, {'submissionId': sub2})[0] == 200)
s, body, _ = call('GET', f'/api/topics/{tid}/outline/submissions/{sub1}/file', stu)
check('bản v1 cũ vẫn tải được sau khi duyệt', s == 200 and body == v1)

# Báo cáo giữa kỳ / cuối kỳ
milestone(rid, 'Midterm', d(-1), d(5), d(6))
mid = pdf('mid')
s, r, _ = call('POST', f'/api/topics/{tid}/submissions', stu, multipart={'kind': 'midterm', 'file': ('gk.pdf', mid), 'note': ''})
check('nộp báo cáo giữa kỳ', s == 201, (s, r))
midid = [v for k in r['data']['kinds'] if k['kind'] == 'midterm' for v in k['versions']][0]['id']
s, body, _ = call('GET', f'/api/submissions/{midid}/file', lec)
check('GV tải giữa kỳ đúng byte', s == 200 and body == mid)
milestone(rid, 'Final', d(-1), d(5), d(6))
fin = pdf('fin')
s, r, _ = call('POST', f'/api/topics/{tid}/submissions', stu, multipart={'kind': 'final', 'file': ('ck.pdf', fin), 'note': 'Lần 1'})
check('nộp báo cáo cuối kỳ', s == 201, (s, r))
s, r, _ = call('POST', f'/api/topics/{tid}/submissions/requests', lec, {'kind': 'final', 'content': 'Sửa kết luận'})
check('GVHD tạo yêu cầu sửa cuối kỳ', s in (200, 201), (s, r))

# Khóa luận: nộp hai bản, chốt thủ công bị chặn khi còn yêu cầu cuối kỳ mở, rồi job tự chốt bản mới nhất.
milestone(rid, 'Finalize', d(-2), d(2), None)
t1 = pdf('t1'); t2 = pdf('t2')
s, r, _ = call('POST', f'/api/topics/{tid}/submissions', stu, multipart={'kind': 'thesis', 'file': ('kl1.pdf', t1), 'note': ''})
check('nộp khóa luận v1', s == 201, (s, r))
s, r, _ = call('POST', f'/api/topics/{tid}/submissions', stu, multipart={'kind': 'thesis', 'file': ('kl2.pdf', t2), 'note': ''})
check('nộp khóa luận v2', s == 201, (s, r))
vers = [v for k in r['data']['kinds'] if k['kind'] == 'thesis' for v in k['versions']]
newest = vers[0]['id']
check('chốt thủ công bị chặn khi còn yêu cầu sửa cuối kỳ', call('POST', f'/api/topics/{tid}/thesis/lock', stu, {'submissionId': newest})[0] == 409)
milestone(rid, 'Finalize', d(-5), d(-1), None)
print('Chờ job tự chốt bản cuối (tối đa 3 phút)...', flush=True)
locked = wait_for(f'select "FinalThesisSubmissionId" from "ThesisTopics" where "Id"=\'{tid}\'', newest, 200)
check('job tự chốt đúng bản mới nhất khi hết hạn', locked)
time.sleep(70)
check('job chạy lặp không nhân đôi lịch sử chốt', sql(f'select count(*) from "TopicHistoryEntries" where "TopicId"=\'{tid}\' and "Action"=\'Hệ thống chốt bản khóa luận cuối\'') == '1')
check('sau khi chốt không tạo thêm yêu cầu sửa cuối kỳ', call('POST', f'/api/topics/{tid}/submissions/requests', lec, {'kind': 'final', 'content': 'thêm'})[0] == 409)
s, body, _ = call('GET', f'/api/submissions/{vers[1]["id"]}/file', stu)
check('bản khóa luận cũ vẫn tải được', s == 200 and body == t1)

print('Đợt thử nghiệm:', name, 'id =', rid)
sql(f"update \"ThesisRounds\" set \"Status\"='Draft' where \"Id\"='{rid}'")
print('dọn đợt thử nghiệm:', call('DELETE', f'/api/rounds/{rid}', staff)[0])
fails = [n for n, ok in log if not ok]
print('\nTỔNG: %d kiểm tra, %d lỗi' % (len(log), len(fails)))
for n in fails: print('  FAIL', n)
sys.exit(1 if fails else 0)
