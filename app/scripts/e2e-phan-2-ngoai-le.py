"""E2E trên hệ thống chạy thật (compose.yaml: Postgres + MinIO + API). Chỉ dùng tài khoản mẫu và dọn đợt đã tạo ở cuối.
Chạy sau: docker compose -f app/compose.yaml up -d --build; python -X utf8 -I e2e-phan-2-ngoai-le.py. Dùng tài khoản mẫu của DataSeeder, tự xóa đợt đã tạo.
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
rid = call('POST', '/api/rounds', staff, {'name': name, 'program': 'Văn bằng 1', 'periodLabel': 'E2E'})[1]['data']['id']
keys = ['topicSubmission', 'topicRegistration', 'outline', 'midterm', 'final', 'reviewSchedule', 'defenseSchedule', 'grading', 'finalize']
ms = [{'key': k, 'startDate': d(-1 if i == 0 else i * 3), 'endDate': d(1 if i == 0 else i * 3 + 2), 'notifyAudience': 'Tất cả',
       'allowLate': True if k in ('outline', 'midterm', 'final') else None, 'lateEndDate': d(i * 3 + 3) if k in ('outline', 'midterm', 'final') else None} for i, k in enumerate(keys)]
call('PUT', f'/api/rounds/{rid}/milestones', staff, {'milestones': ms})
call('POST', f'/api/rounds/{rid}/lecturers', staff, {'codes': ['GV0001']})
call('POST', f'/api/rounds/{rid}/students', staff, {'codes': ['22520001']})
call('POST', f'/api/rounds/{rid}/open', staff)
tid = call('POST', '/api/topics', lec, {'roundId': rid, 'title': 'E2E ngoại lệ', 'field': 'CNPM', 'description': 'Mô tả'})[1]['data']['id']
milestone(rid, 'TopicSubmission', d(-3), d(-1))
call('POST', f'/api/rounds/{rid}/topics/publish', staff)
check('SV ghi danh', call('POST', f'/api/topics/{tid}/registration', stu, {'memberCodes': []})[0] == 200)
milestone(rid, 'TopicRegistration', d(-3), d(-1))
print('Chờ job đóng đăng ký...', flush=True)
check('job chuyển InProgress', wait_for(f'select "Status" from "ThesisTopics" where "Id"=\'{tid}\'', 'InProgress', 400))
milestone(rid, 'Final', d(-5), d(-1), None)
time.sleep(70)
check('hết hạn gốc, không có bản: job không tự chốt/kết thúc', sql(f'select "Status"||\'|\'||coalesce("FinalThesisSubmissionId"::text,\'\') from "ThesisTopics" where "Id"=\'{tid}\'') == 'InProgress|')
check('Giáo vụ chưa thể kết thúc khi chưa cấp hạn bổ sung', call('POST', f'/api/topics/{tid}/thesis/ineligible', staff, {'reason': 'x'})[0] == 409)
check('Giáo vụ cấp hạn bổ sung có lý do', call('POST', f'/api/topics/{tid}/thesis/extension', staff, {'endDate': d(1), 'reason': 'Ngoại lệ E2E'})[0] == 200)
check('cấp hạn lần hai bị từ chối', call('POST', f'/api/topics/{tid}/thesis/extension', staff, {'endDate': d(3), 'reason': 'Lần hai'})[0] == 409)
check('chưa hết hạn bổ sung thì chưa kết thúc được', call('POST', f'/api/topics/{tid}/thesis/ineligible', staff, {'reason': 'x'})[0] == 409)
sql(f'update "ThesisTopics" set "ThesisExtensionEnd"=\'{d(-1)}\' where "Id"=\'{tid}\'')
time.sleep(70)
check('hết hạn bổ sung vẫn không có bản: job không tự kết thúc', sql(f'select "Status" from "ThesisTopics" where "Id"=\'{tid}\'') == 'InProgress')
check('SV nộp sau hạn bổ sung bị chặn', call('POST', f'/api/topics/{tid}/submissions', stu, multipart={'kind': 'final', 'file': ('kl.pdf', pdf('late')), 'note': 'Bản cuối'})[0] == 409)
check('lý do bắt buộc', call('POST', f'/api/topics/{tid}/thesis/ineligible', staff, {'reason': ' '})[0] in (400, 422))
check('SV không được kết thúc', call('POST', f'/api/topics/{tid}/thesis/ineligible', stu, {'reason': 'x'})[0] == 403)
check('Giáo vụ kết thúc Không đủ điều kiện công bố', call('POST', f'/api/topics/{tid}/thesis/ineligible', staff, {'reason': 'Không nộp báo cáo cuối kỳ'})[0] == 200)
check('trạng thái Ineligible', sql(f'select "Status" from "ThesisTopics" where "Id"=\'{tid}\'') == 'Ineligible')
check('kết thúc lặp bị từ chối', call('POST', f'/api/topics/{tid}/thesis/ineligible', staff, {'reason': 'Lặp'})[0] == 409)
check('chỉ một lịch sử kết thúc', sql(f'select count(*) from "TopicHistoryEntries" where "TopicId"=\'{tid}\' and "Action"=\'Không đủ điều kiện công bố\'') == '1')
check('đề tài đã kết thúc không nộp lại được', call('POST', f'/api/topics/{tid}/submissions', stu, multipart={'kind': 'final', 'file': ('kl.pdf', pdf('x')), 'note': 'Bản cuối'})[0] == 409)
sql(f"update \"ThesisRounds\" set \"Status\"='Draft' where \"Id\"='{rid}'")
print('dọn đợt thử nghiệm:', call('DELETE', f'/api/rounds/{rid}', staff)[0])
fails = [n for n, ok in log if not ok]
print('TỔNG: %d kiểm tra, %d lỗi' % (len(log), len(fails)))
for n in fails: print('  FAIL', n)
