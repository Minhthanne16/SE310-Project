'use client';

import { FormEvent, useEffect, useMemo, useState } from 'react';
import Link from 'next/link';
import Image from 'next/image';
import toast from 'react-hot-toast';
import { ArrowDown, ArrowUpRight, Search } from 'lucide-react';
import { apiRequest } from '@/api/request';
import { AppToaster } from '@/components/ui/AppToaster';
import { ROLE_HOME } from '@/features/auth/roles';
import {
  authService as defaultAuthService,
  type AuthService,
} from '@/features/auth/services/authService';
import { NotificationBell } from '@/features/navigation/components/NotificationBell';
import { useDemoClock } from '@/features/navigation/components/DemoClockBar';
import { roundService } from '@/features/rounds/services/roundService';
import { StudentWorkspaceBlock } from '@/features/student-home/StudentWorkspaceBlock';
import {
  loadStudentHome,
  type StudentHomeData,
} from '@/features/student-home/studentHome';
import { loadDemoClock } from '@/lib/demoClock';
import type { CurrentUser } from '@/types/auth';
import { UIT_LINK_GROUPS } from './uitLinks';
import './public-home.css';

type PublicTopic = { id: string; title: string; field: string; period: string };

interface PublicHomeProps {
  authService?: AuthService;
  // Nguồn dữ liệu khối "Khóa luận của bạn" (chỉ Sinh viên).
  loadStudent?: () => Promise<StudentHomeData>;
  // Hôm nay (yyyy-MM-dd); mặc định theo đồng hồ của roundService.
  today?: string;
}

const periodOf = (topic: PublicTopic) => topic.period || 'Đợt khóa luận trước';

const defaultLoadStudent = () => loadStudentHome();

// Trang `/`: khách thấy trang công khai; Sinh viên đăng nhập thấy khối "Khóa luận của bạn"
// thay hero (PDR-089); Giảng viên và Giáo vụ có nút "Vào trang làm việc". Kho đề tài luôn hiện.
export function PublicHome({
  authService = defaultAuthService,
  loadStudent = defaultLoadStudent,
  today = roundService.today,
}: PublicHomeProps = {}) {
  // Giờ giả lập (chỉ dev): nạp xong thì trang vẽ lại để `today` mặc định theo ngày giả.
  useDemoClock();
  useEffect(() => {
    void loadDemoClock();
  }, []);
  const [user, setUser] = useState<CurrentUser | null>(null);
  const [loggingOut, setLoggingOut] = useState(false);
  const [input, setInput] = useState('');
  const [query, setQuery] = useState('');
  const [retry, setRetry] = useState(0);
  const [field, setField] = useState('');
  const [period, setPeriod] = useState('');
  const [topics, setTopics] = useState<PublicTopic[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  // Không có phiên hoặc lỗi mạng: giữ chế độ khách.
  useEffect(() => {
    let cancelled = false;
    authService
      .getCurrentUser()
      .then((current) => {
        if (!cancelled)
          setUser(current && !current.mustChangePassword ? current : null);
      })
      .catch(() => {
        if (!cancelled) setUser(null);
      });
    return () => {
      cancelled = true;
    };
  }, [authService]);

  const logout = async () => {
    setLoggingOut(true);
    try {
      await authService.logout();
      setUser(null);
    } catch {
      toast.error('Không đăng xuất được. Kiểm tra kết nối rồi thử lại.');
    } finally {
      setLoggingOut(false);
    }
  };

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    setError('');
    apiRequest<PublicTopic[]>(
      `/topics/archive?search=${encodeURIComponent(query)}`,
      { signal: controller.signal },
    )
      .then(setTopics)
      .catch((reason: unknown) => {
        if (!controller.signal.aborted)
          setError(
            reason instanceof Error ? reason.message : 'Không tải được đề tài.',
          );
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [query, retry]);

  const fields = useMemo(
    () =>
      [...new Set(topics.map((topic) => topic.field))].sort((a, b) =>
        a.localeCompare(b, 'vi'),
      ),
    [topics],
  );
  // API trả đợt mới nhất trước, nên thứ tự nhóm giữ nguyên thứ tự xuất hiện.
  const periods = [...new Set(topics.map(periodOf))];
  const visible = topics.filter(
    (topic) =>
      (!field || topic.field === field) &&
      (!period || periodOf(topic) === period),
  );

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setField('');
    setPeriod('');
    setQuery(input.trim());
  }

  return (
    <main className="public-home">
      <header className="public-header">
        <Link
          className="public-brand"
          href="/"
          aria-label="UIT-ĐKKLTN, về trang chủ"
        >
          <Image src="/uit-mark.png" alt="" width={320} height={182} priority />
          <span>
            ĐĂNG KÝ KHÓA LUẬN
            <br />
            TỐT NGHIỆP
          </span>
        </Link>
        <nav aria-label="Điều hướng chính">
          <a href="#kho-de-tai">Kho đề tài</a>
          <a href="#trang-uit">Các trang UIT</a>
          {user?.role === 'Student' ? (
            <span className="public-account">
              <NotificationBell />
              <Link href="/ho-so">Hồ sơ</Link>
              <button
                type="button"
                className="app-button"
                disabled={loggingOut}
                onClick={() => void logout()}
              >
                Đăng xuất
              </button>
            </span>
          ) : user ? (
            <Link
              className="app-button app-button-primary public-login"
              href={ROLE_HOME[user.role]}
            >
              Vào trang làm việc <ArrowUpRight size={16} aria-hidden="true" />
            </Link>
          ) : (
            <Link className="app-button public-login" href="/login">
              Đăng nhập <ArrowUpRight size={16} aria-hidden="true" />
            </Link>
          )}
        </nav>
      </header>
      {user?.role === 'Student' && <AppToaster />}
      {user?.role === 'Student' ? (
        <StudentWorkspaceBlock load={loadStudent} today={today} />
      ) : (
        <section className="public-hero" aria-labelledby="public-title">
          <div className="public-hero-copy">
            <h1 id="public-title">Mỗi khóa luận mở ra một hướng đi.</h1>
            <p>
              Tra cứu đề tài khóa luận tốt nghiệp các năm trước của sinh viên
              Trường Đại học Công nghệ Thông tin, rồi tìm hướng đi cho đề tài
              của bạn.
            </p>
            <a className="app-button app-button-primary" href="#kho-de-tai">
              Tra cứu đề tài các năm trước{' '}
              <ArrowDown size={16} aria-hidden="true" />
            </a>
          </div>
          <div className="public-orbit">
            <span className="public-orbit-ring" aria-hidden="true" />
            <Image
              src="/uit-logo.png"
              alt="Logo 20 năm Trường Đại học Công nghệ Thông tin, 2006 – 2026"
              width={960}
              height={649}
              priority
            />
          </div>
        </section>
      )}
      <section
        className="public-archive"
        id="kho-de-tai"
        aria-labelledby="archive-title"
      >
        <div className="public-section-head">
          <h2 id="archive-title">Kho đề tài các năm trước</h2>
          <p>
            Tìm theo tên đề tài hoặc lĩnh vực, rồi lọc theo học kỳ. Chỉ đề tài
            đã hoàn tất mới có trong kho.
          </p>
        </div>
        <form className="public-search" onSubmit={submit} role="search">
          <Search size={20} aria-hidden="true" />
          <label className="app-visually-hidden" htmlFor="topic-search">
            Tìm đề tài
          </label>
          <input
            id="topic-search"
            value={input}
            onChange={(event) => setInput(event.target.value)}
            maxLength={100}
            placeholder="Tìm tên đề tài hoặc lĩnh vực..."
          />
          <button className="app-button app-button-primary" type="submit">
            Tìm kiếm
          </button>
        </form>
        {periods.length > 1 && (
          <div
            className="public-fields app-segmented"
            role="group"
            aria-label="Lọc theo học kỳ"
          >
            {['', ...periods].map((name) => (
              <button
                aria-pressed={period === name}
                onClick={() => setPeriod(name)}
                type="button"
                key={name}
              >
                {name || 'Mọi học kỳ'}
              </button>
            ))}
          </div>
        )}
        {fields.length > 0 && (
          <div
            className="public-fields app-segmented"
            role="group"
            aria-label="Lọc theo lĩnh vực"
          >
            <button
              aria-pressed={field === ''}
              onClick={() => setField('')}
              type="button"
            >
              Mọi lĩnh vực
            </button>
            {fields.map((name) => (
              <button
                aria-pressed={field === name}
                onClick={() => setField(name)}
                type="button"
                key={name}
              >
                {name}
              </button>
            ))}
          </div>
        )}
        {loading ? (
          <div className="status-state app-empty" role="status">
            Đang tải đề tài...
          </div>
        ) : error ? (
          <div className="status-state" role="alert">
            {error}{' '}
            <button
              className="app-button"
              onClick={() => setRetry(retry + 1)}
              type="button"
            >
              Thử lại
            </button>
          </div>
        ) : visible.length === 0 ? (
          <div className="status-state app-empty">
            <strong>Chưa tìm thấy đề tài</strong>
            <p>
              Thử từ khóa hoặc lĩnh vực khác. Đề tài chỉ xuất hiện sau khi hoàn
              tất.
            </p>
          </div>
        ) : (
          <>
            <p className="public-count" role="status">
              {visible.length} đề tài tham khảo
            </p>
            {periods.map((name) => {
              const rows = visible.filter((topic) => periodOf(topic) === name);
              return rows.length === 0 ? null : (
                <section className="public-period" key={name}>
                  <h3>
                    {name} <span>{rows.length} đề tài</span>
                  </h3>
                  <ul>
                    {rows.map((topic) => (
                      <li key={topic.id}>
                        <h4>{topic.title}</h4>
                        <span className="app-chip app-chip-info">
                          {topic.field}
                        </span>
                      </li>
                    ))}
                  </ul>
                </section>
              );
            })}
            {topics.length === 100 && (
              <p className="public-limit">
                Hiển thị 100 kết quả đầu tiên. Hãy nhập từ khóa để tìm chính xác
                hơn.
              </p>
            )}
          </>
        )}
      </section>
      <section
        className="public-links"
        id="trang-uit"
        aria-labelledby="links-title"
      >
        <h2 id="links-title">Các trang của UIT</h2>
        <div className="public-link-groups">
          {UIT_LINK_GROUPS.map((group) => (
            <div key={group.title}>
              <h3>{group.title}</h3>
              <ul>
                {group.links.map((link) => (
                  <li key={link.host}>
                    <a
                      href={`https://${link.host}/`}
                      target="_blank"
                      rel="noopener noreferrer"
                    >
                      <span>
                        {link.name}
                        <small>{link.host}</small>
                      </span>
                      <ArrowUpRight size={16} aria-hidden="true" />
                    </a>
                  </li>
                ))}
              </ul>
            </div>
          ))}
        </div>
      </section>
      <footer className="public-footer">
        <strong>UIT-ĐKKLTN</strong>
        <p>
          Đồ án môn SE310, không phải cổng thông tin chính thức của trường. Kho
          đề tài hiện chứa dữ liệu minh họa.
        </p>
      </footer>
    </main>
  );
}
