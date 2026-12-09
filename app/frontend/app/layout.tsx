import type { Metadata } from 'next';
import { Inter, JetBrains_Mono } from 'next/font/google';
import '../src/index.css';

// Phông theo docs/DESIGN.md: Inter cho giao diện, JetBrains Mono chỉ cho mã, route, tên tệp.
const inter = Inter({
  subsets: ['vietnamese', 'latin'],
  display: 'swap',
  variable: '--font-inter',
});

const jetBrainsMono = JetBrains_Mono({
  subsets: ['vietnamese', 'latin'],
  weight: ['400', '500'],
  display: 'swap',
  variable: '--font-jetbrains-mono',
});

export const metadata: Metadata = {
  title: 'QLKLTN',
  description: 'Quản lý khóa luận tốt nghiệp',
};

export default function RootLayout({
  children,
}: Readonly<{ children: React.ReactNode }>) {
  return (
    <html lang="vi" className={`${inter.variable} ${jetBrainsMono.variable}`}>
      <body suppressHydrationWarning>{children}</body>
    </html>
  );
}
