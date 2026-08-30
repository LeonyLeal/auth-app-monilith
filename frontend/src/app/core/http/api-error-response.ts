export interface RegisterRequest {
  name: string;
  email: string;
  password: string;
  confirmPassword: string;
}

export interface RegisterResponse {
  id: string;
  name: string;
  email: string;
}

export interface ApiErrorResponse {
  code?: string;
  errors?: Record<string, string[]>;
  traceId?: string;
}
