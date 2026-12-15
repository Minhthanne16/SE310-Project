import { ApiError, apiRequest } from '@/api/request';
import type { ActivationCodeSent, CurrentUser } from '@/types/auth';

export type LoginResult = 'success' | 'mustChangePassword';

// Hợp đồng chung cho mọi cài đặt xác thực (API thật hoặc mock demo).
// Component chỉ phụ thuộc interface này, nên đổi cài đặt không phải sửa UI.
export interface AuthService {
  login(email: string, password: string): Promise<LoginResult>;
  // Trả null khi chưa có phiên hợp lệ (401).
  getCurrentUser(): Promise<CurrentUser | null>;
  sendActivationCode(): Promise<ActivationCodeSent>;
  changeInitialPassword(
    currentPassword: string,
    newPassword: string,
    activationCode: string,
  ): Promise<void>;
  // Đổi mật khẩu thông thường (Hồ sơ cá nhân), khác đổi mật khẩu lần đầu.
  // Sinh viên gửi kèm OTP đã nhận qua sendActivationCode (PDR-083).
  changePassword(
    currentPassword: string,
    newPassword: string,
    activationCode?: string,
  ): Promise<void>;
  logout(): Promise<void>;
}

// Phiên đăng nhập là JWT trong cookie HttpOnly do backend đặt; frontend không
// đọc hay lưu token, trình duyệt tự gửi cookie qua proxy /api cùng origin.
export const authService: AuthService = {
  async login(email, password) {
    const user = await apiRequest<CurrentUser>('/auth/login', {
      method: 'POST',
      body: JSON.stringify({ email, password }),
    });
    return user.mustChangePassword ? 'mustChangePassword' : 'success';
  },

  async getCurrentUser() {
    try {
      return await apiRequest<CurrentUser>('/auth/me');
    } catch (err: unknown) {
      if (err instanceof ApiError && err.status === 401) return null;
      throw err;
    }
  },

  // Gửi OTP xác nhận đổi mật khẩu tới email của sinh viên đang đăng nhập.
  async sendActivationCode() {
    return apiRequest<ActivationCodeSent>('/auth/activation-code', {
      method: 'POST',
    });
  },

  async changeInitialPassword(currentPassword, newPassword, activationCode) {
    await apiRequest<CurrentUser>('/auth/change-initial-password', {
      method: 'POST',
      body: JSON.stringify({ currentPassword, newPassword, activationCode }),
    });
  },

  // Backend xoay SecurityStamp nên token cũ hết hiệu lực; phiên hiện tại nhận
  // cookie mới qua Set-Cookie.
  async changePassword(currentPassword, newPassword, activationCode) {
    await apiRequest<CurrentUser>('/auth/change-password', {
      method: 'POST',
      body: JSON.stringify({ currentPassword, newPassword, activationCode }),
    });
  },

  async logout() {
    await apiRequest<boolean>('/auth/logout', { method: 'POST' });
  },
};

export function getCurrentUser(): Promise<CurrentUser> {
  return apiRequest<CurrentUser>('/auth/me');
}
