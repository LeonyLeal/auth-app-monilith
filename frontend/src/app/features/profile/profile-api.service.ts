import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { AuthUser } from '../../core/auth/auth.models';
import { UpdateProfileRequest } from './profile.models';

@Injectable({ providedIn: 'root' })
export class ProfileApiService {
  private readonly http = inject(HttpClient);

  public getProfile(): Observable<AuthUser> {
    return this.http.get<AuthUser>('/api/users/me', { withCredentials: true });
  }

  public updateProfile(request: UpdateProfileRequest): Observable<AuthUser> {
    return this.http.put<AuthUser>('/api/users/me', request, { withCredentials: true });
  }
}
