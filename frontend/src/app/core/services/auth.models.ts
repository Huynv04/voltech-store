export type UserRole = 'Customer' | 'Admin' | 'Shipper';

export interface AuthUser {
  id: number;
  email: string;
  fullName: string;
  phoneNumber: string;
  role: UserRole;
  avatarUrl: string | null;
}

export interface AuthSession {
  accessToken: string;
  refreshToken: string;
  expiresAt: string;
  user: AuthUser;
}

export interface LoginRequest {
  email: string;
  password: string;
}

export interface RegisterRequest extends LoginRequest {
  fullName: string;
  phoneNumber: string;
  confirmPassword: string;
}
