import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { RegisterComponent } from './register.component';

describe('RegisterComponent', () => {
  let httpTesting: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [RegisterComponent],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });

    httpTesting = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpTesting.verify();
  });

  it('does not send an HTTP request for an empty form', () => {
    const fixture = TestBed.createComponent(RegisterComponent);
    const component = fixture.componentInstance;

    component.submit();

    expect(component.form.invalid).toBeTrue();
    httpTesting.expectNone('/api/auth/register');
  });

  it('does not send an HTTP request when password confirmation mismatches', () => {
    const fixture = TestBed.createComponent(RegisterComponent);
    const component = fixture.componentInstance;

    component.form.setValue({
      name: 'Ada Lovelace',
      email: 'ada@example.com',
      password: 'secret123',
      confirmPassword: 'different',
    });

    component.submit();

    expect(component.form.invalid).toBeTrue();
    httpTesting.expectNone('/api/auth/register');
  });

  it('sends a valid form to the auth endpoint', () => {
    const fixture = TestBed.createComponent(RegisterComponent);
    const component = fixture.componentInstance;
    const request = {
      name: 'Ada Lovelace',
      email: 'ada@example.com',
      password: 'secret123',
      confirmPassword: 'secret123',
    };

    component.form.setValue(request);
    component.submit();

    const httpRequest = httpTesting.expectOne('/api/auth/register');
    expect(httpRequest.request.method).toBe('POST');
    expect(httpRequest.request.body).toEqual(request);
    httpRequest.flush(
      { id: 'id', name: 'Ada Lovelace', email: 'ada@example.com' },
      { status: 201, statusText: 'Created' },
    );
  });
});
