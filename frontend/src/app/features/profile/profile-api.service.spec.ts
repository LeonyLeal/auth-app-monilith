import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { AuthUser } from '../../core/auth/auth.models';
import { ProfileApiService } from './profile-api.service';
import { UpdateProfileRequest } from './profile.models';

describe('ProfileApiService', () => {
  let api: ProfileApiService;
  let httpTesting: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });

    api = TestBed.inject(ProfileApiService);
    httpTesting = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpTesting.verify());

  it('gets the current profile with credentials', () => {
    let result: AuthUser | undefined;

    api.getProfile().subscribe((response) => (result = response));

    const request = httpTesting.expectOne('/api/users/me');
    expect(request.request.method).toBe('GET');
    expect(request.request.withCredentials).toBeTrue();
    request.flush(profileResponse());
    expect(result).toEqual(profileResponse());
  });

  it('updates the current profile with credentials and the exact request body', () => {
    const profileRequest: UpdateProfileRequest = {
      name: 'Ada Byron Lovelace',
      email: 'ada.byron@example.com',
      currentPassword: 'current-password',
      newPassword: 'new-password',
      confirmNewPassword: 'new-password',
    };
    let result: AuthUser | undefined;

    api.updateProfile(profileRequest).subscribe((response) => (result = response));

    const request = httpTesting.expectOne('/api/users/me');
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual(profileRequest);
    expect(request.request.withCredentials).toBeTrue();
    request.flush(profileResponse());
    expect(result).toEqual(profileResponse());
  });
});

function profileResponse(): AuthUser {
  return { id: 'user-1', name: 'Ada Lovelace', email: 'ada@example.com' };
}
