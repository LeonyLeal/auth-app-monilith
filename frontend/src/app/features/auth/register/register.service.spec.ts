import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';

import { RegisterRequest } from '../../../core/http/api-error-response';
import { RegisterService } from './register.service';

describe('RegisterService', () => {
  let service: RegisterService;
  let httpTesting: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });

    service = TestBed.inject(RegisterService);
    httpTesting = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpTesting.verify();
  });

  it('posts registration data to the auth endpoint', () => {
    const request: RegisterRequest = {
      name: 'Ada Lovelace',
      email: 'ada@example.com',
      password: 'secret123',
      confirmPassword: 'secret123',
    };

    let response: unknown;
    service.register(request).subscribe((value) => {
      response = value;
    });

    const httpRequest = httpTesting.expectOne('/api/auth/register');
    expect(httpRequest.request.method).toBe('POST');
    expect(httpRequest.request.body).toEqual(request);
    httpRequest.flush(
      { id: 'id', name: 'Ada Lovelace', email: 'ada@example.com' },
      { status: 201, statusText: 'Created' },
    );
    expect(Object.keys(response as object).sort()).toEqual(['email', 'id', 'name']);
    expect(response).toEqual({ id: 'id', name: 'Ada Lovelace', email: 'ada@example.com' });
  });
});
