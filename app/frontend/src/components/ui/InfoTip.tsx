'use client';

import React, { useEffect, useId, useRef, useState } from 'react';
import { Info } from 'lucide-react';

interface InfoTipProps {
  // Tên nút cho trình đọc màn hình, ví dụ "Giải thích hệ số tính điểm".
  label: string;
  children: React.ReactNode;
}

const EDGE = 16;
const MAX_WIDTH = 360;

// Dòng giải thích gói vào nút ⓘ cạnh tiêu đề: mở khi rê chuột, khi focus bàn
// phím và khi chạm (điện thoại không có hover); Escape hoặc bấm ra ngoài đóng.
// Khung dùng position: fixed để không bị khối overflow: hidden cắt mất.
export const InfoTip: React.FC<InfoTipProps> = ({ label, children }) => {
  const [position, setPosition] = useState<React.CSSProperties | null>(null);
  const wrapperRef = useRef<HTMLSpanElement>(null);
  const buttonRef = useRef<HTMLButtonElement>(null);
  const id = useId();
  const open = position !== null;

  const show = () => {
    const rect = buttonRef.current!.getBoundingClientRect();
    const width = Math.min(MAX_WIDTH, window.innerWidth - EDGE * 2);
    const left = Math.max(
      EDGE,
      Math.min(rect.left, window.innerWidth - width - EDGE),
    );
    setPosition({ top: rect.bottom, left, width });
  };
  const hide = () => setPosition(null);

  useEffect(() => {
    if (!open) return;
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') hide();
    };
    const onPointer = (e: Event) => {
      if (!wrapperRef.current?.contains(e.target as Node)) hide();
    };
    document.addEventListener('keydown', onKey);
    document.addEventListener('pointerdown', onPointer);
    // Cuộn trang thì khung fixed lệch khỏi nút nên đóng lại.
    window.addEventListener('scroll', hide, true);
    return () => {
      document.removeEventListener('keydown', onKey);
      document.removeEventListener('pointerdown', onPointer);
      window.removeEventListener('scroll', hide, true);
    };
  }, [open]);

  return (
    <span
      ref={wrapperRef}
      className="app-info-tip"
      onMouseEnter={show}
      onMouseLeave={hide}
      onBlur={(e) => {
        if (!e.currentTarget.contains(e.relatedTarget as Node | null)) hide();
      }}
    >
      <button
        ref={buttonRef}
        type="button"
        className="app-icon-button app-info-tip-button"
        aria-label={label}
        aria-expanded={open}
        aria-describedby={id}
        onFocus={show}
        onClick={show}
      >
        <Info size={20} strokeWidth={1.8} aria-hidden="true" />
      </button>
      <span
        className={`app-info-pop${open ? ' is-open' : ''}`}
        style={position ?? undefined}
      >
        <span id={id} role="tooltip" className="app-info-pop-box">
          {children}
        </span>
      </span>
    </span>
  );
};
