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
    expect(component.form.controls.name.hasError('required')).toBeTrue();
    expect(component.form.controls.email.hasError('required')).toBeTrue();
    expect(component.form.controls.password.hasError('required')).toBeTrue();
    expect(component.form.controls.confirmPassword.hasError('required')).toBeTrue();
    httpTesting.expectNone('/api/auth/register');
  });

  it('renders every registration input with a contrasting background and border', () => {
    const fixture = TestBed.createComponent(RegisterComponent);

    fixture.detectChanges();

    const inputs = fixture.nativeElement.querySelectorAll('input');

    expect(inputs.length).toBe(4);
    inputs.forEach((input: HTMLInputElement) => {
      expect(input.classList).toContain('bg-background');
      expect(input.classList).toContain('border-input');
    });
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
    expect(component.form.hasError('passwordMismatch')).toBeTrue();
    httpTesting.expectNone('/api/auth/register');
  });

  it('rejects a name shorter than 3 characters without sending a request', () => {
    const fixture = TestBed.createComponent(RegisterComponent);
    const component = fixture.componentInstance;

    component.form.setValue({
      name: 'ab',
      email: 'ada@example.com',
      password: 'secret123',
      confirmPassword: 'secret123',
    });

    component.submit();

    expect(component.form.invalid).toBeTrue();
    expect(component.form.controls.name.hasError('minlength')).toBeTrue();
    httpTesting.expectNone('/api/auth/register');
  });

  it('rejects whitespace-only name, email, and password values', () => {
    const fixture = TestBed.createComponent(RegisterComponent);
    const component = fixture.componentInstance;

    component.form.setValue({
      name: '   ',
      email: '   ',
      password: '      ',
      confirmPassword: '      ',
    });

    component.submit();

    expect(component.form.invalid).toBeTrue();
    expect(component.form.controls.name.hasError('required')).toBeTrue();
    expect(component.form.controls.email.hasError('required')).toBeTrue();
    expect(component.form.controls.password.hasError('required')).toBeTrue();
    httpTesting.expectNone('/api/auth/register');
  });

  it('validates name and email length after trimming outer whitespace', () => {
    const fixture = TestBed.createComponent(RegisterComponent);
    const component = fixture.componentInstance;

    component.form.setValue({
      name: ' ab ',
      email: ` ${'a'.repeat(243)}@example.com `,
      password: 'secret123',
      confirmPassword: 'secret123',
    });

    component.submit();

    expect(component.form.invalid).toBeTrue();
    expect(component.form.controls.name.hasError('minlength')).toBeTrue();
    expect(component.form.controls.email.hasError('maxlength')).toBeTrue();
    httpTesting.expectNone('/api/auth/register');
  });

  it('rejects a name longer than 100 characters without sending a request', () => {
    const fixture = TestBed.createComponent(RegisterComponent);
    const component = fixture.componentInstance;

    component.form.setValue({
      name: 'a'.repeat(101),
      email: 'ada@example.com',
      password: 'secret123',
      confirmPassword: 'secret123',
    });

    component.submit();

    expect(component.form.invalid).toBeTrue();
    expect(component.form.controls.name.hasError('maxlength')).toBeTrue();
    httpTesting.expectNone('/api/auth/register');
  });

  it('rejects an invalid email without sending a request', () => {
    const fixture = TestBed.createComponent(RegisterComponent);
    const component = fixture.componentInstance;

    component.form.setValue({
      name: 'Ada Lovelace',
      email: 'not-an-email',
      password: 'secret123',
      confirmPassword: 'secret123',
    });

    component.submit();

    expect(component.form.invalid).toBeTrue();
    expect(component.form.controls.email.hasError('email')).toBeTrue();
    httpTesting.expectNone('/api/auth/register');
  });

  it('rejects an email longer than 254 characters without sending a request', () => {
    const fixture = TestBed.createComponent(RegisterComponent);
    const component = fixture.componentInstance;

    component.form.setValue({
      name: 'Ada Lovelace',
      email: `${'a'.repeat(243)}@example.com`,
      password: 'secret123',
      confirmPassword: 'secret123',
    });

    component.submit();

    expect(component.form.invalid).toBeTrue();
    expect(component.form.controls.email.hasError('maxlength')).toBeTrue();
    httpTesting.expectNone('/api/auth/register');
  });

  it('rejects a password shorter than 6 characters without sending a request', () => {
    const fixture = TestBed.createComponent(RegisterComponent);
    const component = fixture.componentInstance;

    component.form.setValue({
      name: 'Ada Lovelace',
      email: 'ada@example.com',
      password: '12345',
      confirmPassword: '12345',
    });

    component.submit();

    expect(component.form.invalid).toBeTrue();
    expect(component.form.controls.password.hasError('minlength')).toBeTrue();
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

  it('renders a safe success state with only the returned minimal user', () => {
    const fixture = TestBed.createComponent(RegisterComponent);
    const component = fixture.componentInstance;

    component.form.setValue({
      name: 'Ada Lovelace',
      email: 'ada@example.com',
      password: 'secret123',
      confirmPassword: 'secret123',
    });
    component.submit();

    const request = httpTesting.expectOne('/api/auth/register');
    request.flush({ id: 'id', name: 'Ada Lovelace', email: 'ada@example.com' });
    fixture.detectChanges();

    expect(component.isSuccess).toBeTrue();
    expect(component.registeredUser).toEqual({ id: 'id', name: 'Ada Lovelace', email: 'ada@example.com' });
    expect(Object.keys(component.registeredUser as object).sort()).toEqual(['email', 'id', 'name']);
    expect(fixture.nativeElement.textContent).toContain('Your account has been created.');
    expect(fixture.nativeElement.querySelector('a[href="/login"]')?.textContent).toContain('Continue to login');
  });

  it('maps a 400 field-error response to the matching control', () => {
    const fixture = TestBed.createComponent(RegisterComponent);
    const component = fixture.componentInstance;

    component.form.setValue({
      name: 'Ada Lovelace',
      email: 'ada@example.com',
      password: 'secret123',
      confirmPassword: 'secret123',
    });
    component.submit();

    const request = httpTesting.expectOne('/api/auth/register');
    request.flush(
      {
        type: 'https://httpstatuses.com/400',
        title: 'Validation failed',
        status: 400,
        code: 'validation_error',
        errors: { email: ['Email is already invalid.'] },
        traceId: 'trace-400',
      },
      { status: 400, statusText: 'Bad Request' },
    );

    expect(component.form.controls.email.hasError('server')).toBeTrue();
    expect(component.serverErrors('email')).toEqual(['Email is already invalid.']);
    expect(component.form.controls.name.hasError('server')).toBeFalse();
    expect(component.errorMessage).toBeNull();
  });

  it('renders the safe duplicate-email message for a 409 response', () => {
    const fixture = TestBed.createComponent(RegisterComponent);
    const component = fixture.componentInstance;

    component.form.setValue({
      name: 'Ada Lovelace',
      email: 'ada@example.com',
      password: 'secret123',
      confirmPassword: 'secret123',
    });
    component.submit();

    const request = httpTesting.expectOne('/api/auth/register');
    request.flush(
      {
        type: 'https://httpstatuses.com/409',
        title: 'Email is already registered',
        status: 409,
        code: 'email_already_registered',
        traceId: 'trace-409',
      },
      { status: 409, statusText: 'Conflict' },
    );

    expect(component.errorMessage).toBe('Email is already registered.');
    expect(component.errorMessage).not.toContain('trace-409');
  });

  it('prevents a second request while the first registration is pending', () => {
    const fixture = TestBed.createComponent(RegisterComponent);
    const component = fixture.componentInstance;

    component.form.setValue({
      name: 'Ada Lovelace',
      email: 'ada@example.com',
      password: 'secret123',
      confirmPassword: 'secret123',
    });
    component.submit();

    const request = httpTesting.expectOne('/api/auth/register');
    component.submit();

    expect(component.isSubmitting).toBeTrue();
    httpTesting.expectNone('/api/auth/register');

    request.flush({ id: 'id', name: 'Ada Lovelace', email: 'ada@example.com' });

    expect(component.isSubmitting).toBeFalse();
  });
});
