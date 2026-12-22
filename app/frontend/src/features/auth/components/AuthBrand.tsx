import React from 'react';
import Image from 'next/image';

// Panel trái dùng chung cho Đăng nhập và Quên mật khẩu (artboard DangNhap, QuenMatKhau).
// Chưa có API đợt hiện tại nên chỉ hiển thị tên khoa; không in placeholder của design.
export const AuthBrand: React.FC = () => (
  <section className="login-brand">
    <Image
      className="login-brand-logo"
      src="/uit-logo.png"
      alt="Trường Đại học Công nghệ Thông tin (UIT), 2006 – 2026"
      width={960}
      height={649}
      priority
    />
    <div className="login-brand-copy">
      <h1>
        Khóa luận tốt nghiệp, <em>gọn trong một nơi.</em>
      </h1>
      <p>
        Đăng ký đề tài, nộp đề cương và khóa luận, chấm điểm và nhận kết quả.
      </p>
    </div>
    <div className="login-brand-footer">
      <span>Khoa Công nghệ Phần mềm</span>
    </div>
  </section>
);
