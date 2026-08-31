import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { Router } from '@angular/router';
import { Subject, of, throwError } from 'rxjs';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmCard } from '@spartan-ng/helm/card';
import { HlmInput } from '@spartan-ng/helm/input';
import { HlmLabel } from '@spartan-ng/helm/label';

import { LoginComponent } from './login.component';
import { AuthSessionService } from '../../../core/auth/auth-session.service';

describe('LoginComponent', () => {
  let router: jasmine.SpyObj<Router>;
  let session: jasmine.SpyObj<AuthSessionService>;

  beforeEach(() => {
    router = jasmine.createSpyObj<Router>('Router', ['navigate']);
    session = jasmine.createSpyObj<AuthSessionService>('AuthSessionService', ['login']);
    TestBed.configureTestingModule({
      imports: [LoginComponent],
      providers: [
        { provide: Router, useValue: router },
        { provide: AuthSessionService, useValue: session },
      ],
    });
  });

  it('validates required and email fields before submitting', () => {
    const component = TestBed.createComponent(LoginComponent).componentInstance;

    component.submit();
    expect(component.form.controls.email.hasError('required')).toBeTrue();
    expect(component.form.controls.password.hasError('required')).toBeTrue();

    component.form.controls.email.setValue('not-an-email');
    expect(component.form.controls.email.hasError('email')).toBeTrue();
    expect(session.login).not.toHaveBeenCalled();
  });

  it('navigates to the protected dashboard after a successful login', () => {
    const fixture = TestBed.createComponent(LoginComponent);
    const component = fixture.componentInstance;
    component.form.setValue({ email: 'ada@example.com', password: 'password-for-test' });
    session.login.and.returnValue(successfulSession());

    component.submit();

    expect(router.navigate).toHaveBeenCalledWith(['/dashboard']);
  });

  it('renders one generic error for invalid credentials', () => {
    const fixture = TestBed.createComponent(LoginComponent);
    const component = fixture.componentInstance;
    component.form.setValue({ email: 'ada@example.com', password: 'password-for-test' });
    session.login.and.returnValue(throwError(() => ({ error: { code: 'invalid_credentials' } })));
    component.submit();
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Invalid email or password.');
  });

  it('prevents a duplicate submit while login is loading', () => {
    const component = TestBed.createComponent(LoginComponent).componentInstance;
    component.form.setValue({ email: 'ada@example.com', password: 'password-for-test' });
    const pending = new Subject<ReturnType<typeof sessionResponse>>();
    session.login.and.returnValue(pending.asObservable());

    component.submit();
    component.submit();

    expect(component.isLoading).toBeTrue();
    expect(session.login).toHaveBeenCalledTimes(1);
    pending.next(sessionResponse());
    pending.complete();
  });

  it('uses Spartan UI directives on the inputs and submit button', () => {
    const fixture = TestBed.createComponent(LoginComponent);
    fixture.detectChanges();

    const inputs = fixture.nativeElement.querySelectorAll('input');
    expect(inputs.length).toBe(2);
    inputs.forEach((input: HTMLInputElement) => expect(input.hasAttribute('hlmInput')).toBeTrue());
    expect(fixture.nativeElement.querySelector('button[hlmBtn]')).not.toBeNull();
  });

  it('instantiates the Spartan input, button, label, and card directives', () => {
    const fixture = TestBed.createComponent(LoginComponent);
    fixture.detectChanges();

    expect(fixture.debugElement.queryAll(By.directive(HlmInput))).toHaveSize(2);
    expect(fixture.debugElement.queryAll(By.directive(HlmButton))).toHaveSize(1);
    expect(fixture.debugElement.queryAll(By.directive(HlmLabel))).toHaveSize(2);
    expect(fixture.debugElement.queryAll(By.directive(HlmCard))).toHaveSize(1);
  });
});

function sessionResponse() {
  return {
    accessToken: 'access-token-for-test',
    expiresAtUtc: '2030-01-01T00:00:00.000Z',
    user: { id: 'user-1', name: 'Ada Lovelace', email: 'ada@example.com' },
  };
}

function successfulSession() {
  return of(sessionResponse());
}
