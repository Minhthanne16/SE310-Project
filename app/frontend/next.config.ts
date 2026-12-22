import type { NextConfig } from 'next';

const nextConfig: NextConfig = {
  output: 'standalone',
  // Chỉ có tác dụng với `next dev`: cho máy khác trong mạng LAN mở trang demo (xem docs/DEMO-CLOCK.md).
  // Đặt ALLOWED_DEV_ORIGINS=ip1,ip2 để thay danh sách mặc định.
  allowedDevOrigins: process.env.ALLOWED_DEV_ORIGINS?.split(',').map((o) =>
    o.trim(),
  ) ?? ['192.168.*.*', '10.*.*.*', '172.*.*.*'],
  // Vercel Services không phục vụ /_next/image (404) nên ảnh tĩnh được trả thẳng.
  images: { unoptimized: true },
  // unzipper (qua exceljs) require tùy chọn @aws-sdk/client-s3 mà dự án không cài;
  // để Node nạp exceljs thay vì đóng gói thì bản build máy chủ không phải phân giải nó.
  serverExternalPackages: ['exceljs'],
  experimental: {
    // Proxy /api/* mặc định chỉ chuyển 10 MB thân yêu cầu; bài nộp PDF tối đa 20 MB
    // (PDR-040) + phần đầu multipart, khớp RequestSizeLimit của OutlineController.
    proxyClientMaxBodySize: '21mb',
  },
  // Header chống nhúng khung và đoán kiểu nội dung; HSTS đặt ở proxy HTTPS. Chưa có CSP vì Next.js
  // cần script nội tuyến (shortcut: thêm CSP có nonce khi cần siết thêm).
  async headers() {
    return [
      {
        source: '/:path*',
        headers: [
          { key: 'X-Content-Type-Options', value: 'nosniff' },
          { key: 'X-Frame-Options', value: 'DENY' },
          { key: 'Referrer-Policy', value: 'strict-origin-when-cross-origin' },
          {
            key: 'Permissions-Policy',
            value: 'camera=(), microphone=(), geolocation=()',
          },
        ],
      },
    ];
  },
  async rewrites() {
    return [
      {
        source: '/api/:path*',
        destination: `${process.env.API_INTERNAL_URL ?? 'http://localhost:5290'}/api/:path*`,
      },
    ];
  },
};

export default nextConfig;
