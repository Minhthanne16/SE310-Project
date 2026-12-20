'use client';

import { FormEvent, useEffect, useMemo, useState } from 'react';
import Link from 'next/link';
import toast from 'react-hot-toast';
import { ArrowDown, ArrowUpRight, BookOpen, Search } from 'lucide-react';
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
import './public-home.css';

type PublicTopic = { id: string; title: string; field: string; period: string };

interface PublicHomeProps {
  authService?: AuthService;
  // Nguồn dữ liệu khối "Khóa luận của bạn" (chỉ Sinh viên).
  loadStudent?: () => Promise<StudentHomeData>;
  // Hôm nay (yyyy-MM-dd); mặc định theo đồng hồ của roundService.
  today?: string;
}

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
  const visible = field
    ? topics.filter((topic) => topic.field === field)
    : topics;

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setField('');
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
          <span className="public-brand-mark">UIT</span>
          <span>
            ĐĂNG KÝ KHÓA LUẬN
            <br />
            TỐT NGHIỆP
          </span>
        </Link>
        <nav aria-label="Điều hướng chính">
          <a href="#kho-de-tai">Kho đề tài</a>
          <a href="#ve-uit">Về UIT</a>
          <a href="#lien-he">Liên hệ</a>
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
            <p className="public-eyebrow">
              TRƯỜNG ĐẠI HỌC CÔNG NGHỆ THÔNG TIN · UIT
            </p>
            <h1 id="public-title">
              Mỗi khóa luận
              <br />
              mở ra một <em>hướng đi.</em>
            </h1>
            <p>
              Khám phá những đề tài đã hoàn tất, tìm ý tưởng phù hợp với lĩnh
              vực bạn quan tâm và bắt đầu hành trình khóa luận của riêng mình.
            </p>
            <a className="app-button app-button-primary" href="#kho-de-tai">
              Khám phá đề tài <ArrowDown size={16} aria-hidden="true" />
            </a>
          </div>
          <div className="public-hero-art" aria-hidden="true">
            <span>01 / KHÁM PHÁ</span>
            <strong>
              K<span>L</span>
            </strong>
            <span>Ý TƯỞNG BẮT ĐẦU TỪ SỰ TÒ MÒ</span>
          </div>
        </section>
      )}
      <section
        className="public-archive"
        id="kho-de-tai"
        aria-labelledby="archive-title"
      >
        <div className="public-section-head">
          <div>
            <p className="public-eyebrow">TƯ LIỆU KHÓA LUẬN</p>
            <h2 id="archive-title">Tìm một điểm khởi đầu.</h2>
          </div>
          <p>
            Tra cứu các đề tài đã hoàn tất từ những đợt trước. Dùng tên đề tài
            hoặc lĩnh vực để tìm kiếm.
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
              Tất cả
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
            <div className="public-topic-grid">
              {visible.map((topic, index) => (
                <article className="app-card public-topic" key={topic.id}>
                  <div className="public-topic-top">
                    <span>{String(index + 1).padStart(2, '0')}</span>
                    <BookOpen size={20} aria-hidden="true" />
                  </div>
                  <p className="public-topic-field">{topic.field}</p>
                  <h3>{topic.title}</h3>
                  <p className="public-topic-period">
                    {topic.period || 'Đợt khóa luận trước'}
                  </p>
                </article>
              ))}
            </div>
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
        className="public-about"
        id="ve-uit"
        aria-labelledby="about-title"
      >
        <div>
          <p className="public-eyebrow">VỀ NHÀ TRƯỜNG</p>
          <h2 id="about-title">Học tập, nghiên cứu và tạo nên điều mới.</h2>
        </div>
        <div>
          <p>
            Trường Đại học Công nghệ Thông tin (UIT) là nơi đào tạo và nghiên
            cứu trong lĩnh vực công nghệ thông tin. Trang UIT-ĐKKLTN giúp sinh
            viên theo dõi quá trình khóa luận và tham khảo đề tài từ các khóa
            trước.
          </p>
          <a
            href="https://www.uit.edu.vn/"
            target="_blank"
            rel="noopener noreferrer"
          >
            Tìm hiểu thêm về UIT <ArrowUpRight size={16} aria-hidden="true" />
          </a>
        </div>
      </section>
      <footer className="public-footer" id="lien-he">
        <div>
          <strong>UIT-ĐKKLTN</strong>
          <p>Không gian khóa luận tốt nghiệp dành cho cộng đồng UIT.</p>
        </div>
        <div>
          <span>THÔNG TIN & LIÊN HỆ</span>
          <a
            href="https://www.uit.edu.vn/"
            target="_blank"
            rel="noopener noreferrer"
          >
            Website UIT <ArrowUpRight size={16} aria-hidden="true" />
          </a>
          <a
            href="https://daa.uit.edu.vn/"
            target="_blank"
            rel="noopener noreferrer"
          >
            Phòng Đào tạo UIT <ArrowUpRight size={16} aria-hidden="true" />
          </a>
        </div>
        <p>
          Thông tin chính thức của trường được cập nhật tại các website UIT.
        </p>
      </footer>
    </main>
  );
}
