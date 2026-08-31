import { HttpErrorResponse } from '@angular/common/http';
import { By } from '@angular/platform-browser';
import { provideRouter, RouterLink } from '@angular/router';
import { TestBed } from '@angular/core/testing';
import { Subject, of, throwError } from 'rxjs';

import { AuthSessionService } from '../../core/auth/auth-session.service';
import { AuthUser } from '../../core/auth/auth.models';
import { ProfileApiService } from './profile-api.service';
import { ProfileComponent } from './profile.component';

describe('ProfileComponent', () => {
  let api: jasmine.SpyObj<ProfileApiService>;
  let session: jasmine.SpyObj<AuthSessionService>;

  beforeEach(() => {
    api = jasmine.createSpyObj<ProfileApiService>('ProfileApiService', ['getProfile', 'updateProfile']);
    session = jasmine.createSpyObj<AuthSessionService>('AuthSessionService', ['updateUser']);
    api.getProfile.and.returnValue(of(profile()));

    TestBed.configureTestingModule({
      imports: [ProfileComponent],
      providers: [
        { provide: ProfileApiService, useValue: api },
        { provide: AuthSessionService, useValue: session },
        provideRouter([]),
      ],
    });
  });

  it('loads the profile into name and email without populating password fields', () => {
    const fixture = createComponent();

    expect(api.getProfile).toHaveBeenCalledTimes(1);
    expect(input(fixture, 'name').value).toBe('Ada Lovelace');
    expect(input(fixture, 'email').value).toBe('ada@example.com');
    expect(input(fixture, 'currentPassword').value).toBe('');
    expect(input(fixture, 'newPassword').value).toBe('');
    expect(input(fixture, 'confirmNewPassword').value).toBe('');
  });

  it('retries a failed profile load and displays the profile after the retry succeeds', () => {
    api.getProfile.and.returnValues(
      throwError(() => new HttpErrorResponse({ status: 503 })),
      of(profile()),
    );
    const fixture = createComponent();

    expect(api.getProfile).toHaveBeenCalledTimes(1);
    expect(fixture.nativeElement.textContent).toContain('Unable to load your profile. Please try again.');

    const retryButton = fixture.nativeElement.querySelector('button[type="button"]') as HTMLButtonElement;
    retryButton.click();
    fixture.detectChanges();

    expect(api.getProfile).toHaveBeenCalledTimes(2);
    expect(input(fixture, 'name').value).toBe('Ada Lovelace');
    expect(input(fixture, 'email').value).toBe('ada@example.com');
  });

  it('shows name and email validation errors without sending an invalid profile', () => {
    const fixture = createComponent();
    setInputValue(fixture, 'name', 'Al');
    setInputValue(fixture, 'email', 'invalid');

    save(fixture);

    expect(api.updateProfile).not.toHaveBeenCalled();
    expect(fixture.nativeElement.textContent).toContain('Name must be at least 3 characters.');
    expect(fixture.nativeElement.textContent).toContain('Enter a valid email address.');
  });

  it('requires the complete password group before sending a password change', () => {
    const fixture = createComponent();
    setInputValue(fixture, 'newPassword', 'new-password');

    save(fixture);

    expect(api.updateProfile).not.toHaveBeenCalled();
    expect(fixture.nativeElement.textContent).toContain(
      'Complete all password fields to change your password.',
    );
  });

  it('rejects a whitespace-only name without sending a profile update', () => {
    const fixture = createComponent();
    fixture.componentInstance.form.patchValue({
      name: '   ',
      email: 'ada@example.com',
    });

    save(fixture);

    expect(api.updateProfile).not.toHaveBeenCalled();
    expect(fixture.componentInstance.form.controls.name.hasError('required')).toBeTrue();
  });

  it('rejects a whitespace-only non-empty new password without sending a profile update', () => {
    const fixture = createComponent();
    fixture.componentInstance.form.patchValue({
      name: 'Ada Lovelace',
      email: 'ada@example.com',
      currentPassword: 'current-password',
      newPassword: '   ',
      confirmNewPassword: '   ',
    });

    save(fixture);

    expect(api.updateProfile).not.toHaveBeenCalled();
    expect(fixture.componentInstance.form.controls.newPassword.hasError('required')).toBeTrue();
  });

  it('uses an Angular router link to return to the dashboard', () => {
    const fixture = createComponent();
    const link = fixture.debugElement.query(By.directive(RouterLink));

    expect(link).not.toBeNull();
    expect(link.injector.get(RouterLink).urlTree?.toString()).toBe('/dashboard');
  });

  it('updates the session and clears password fields after a successful profile update', () => {
    const updatedUser: AuthUser = {
      id: 'user-1',
      name: 'Grace Hopper',
      email: 'grace@example.com',
    };
    api.updateProfile.and.returnValue(of(updatedUser));
    const fixture = createComponent();
    setInputValue(fixture, 'name', 'Grace Hopper');
    setInputValue(fixture, 'email', 'grace@example.com');
    setInputValue(fixture, 'currentPassword', 'current-password');
    setInputValue(fixture, 'newPassword', 'new-password');
    setInputValue(fixture, 'confirmNewPassword', 'new-password');

    save(fixture);

    expect(api.updateProfile).toHaveBeenCalledOnceWith({
      name: 'Grace Hopper',
      email: 'grace@example.com',
      currentPassword: 'current-password',
      newPassword: 'new-password',
      confirmNewPassword: 'new-password',
    });
    expect(session.updateUser).toHaveBeenCalledOnceWith(updatedUser);
    expect(fixture.nativeElement.textContent).toContain('Your profile has been updated.');
    expect(input(fixture, 'currentPassword').value).toBe('');
    expect(input(fixture, 'newPassword').value).toBe('');
    expect(input(fixture, 'confirmNewPassword').value).toBe('');
  });

  it('shows a safe server email error without rendering the validation response internals', () => {
    api.updateProfile.and.returnValue(
      throwError(
        () =>
          new HttpErrorResponse({
            status: 400,
            statusText: 'Bad Request',
            error: {
              code: 'validation_error',
              errors: { email: ['Email is invalid.'] },
            },
          }),
      ),
    );
    const fixture = createComponent();

    save(fixture);

    expect(fixture.nativeElement.textContent).toContain('Email is invalid.');
    expect(fixture.nativeElement.textContent).not.toContain('validation_error');
    expect(fixture.nativeElement.textContent).not.toContain('Http failure response');
  });

  it('shows a safe generic message for a non-validation save failure', () => {
    api.updateProfile.and.returnValue(
      throwError(
        () =>
          new HttpErrorResponse({
            status: 500,
            statusText: 'Internal Server Error',
            error: {
              code: 'internal_error',
              message: 'database details',
              traceId: 'trace-123',
            },
          }),
      ),
    );
    const fixture = createComponent();

    save(fixture);

    expect(fixture.nativeElement.textContent).toContain(
      'Unable to update your profile. Please try again.',
    );
    expect(fixture.nativeElement.textContent).not.toContain('internal_error');
    expect(fixture.nativeElement.textContent).not.toContain('database details');
    expect(fixture.nativeElement.textContent).not.toContain('trace-123');
    expect(fixture.nativeElement.textContent).not.toContain('Http failure response');
  });

  it('disables saving and prevents a duplicate update while a request is in flight', () => {
    const update = new Subject<AuthUser>();
    api.updateProfile.and.returnValue(update.asObservable());
    const fixture = createComponent();
    const button = fixture.nativeElement.querySelector('button[type="submit"]') as HTMLButtonElement;

    button.click();
    fixture.detectChanges();
    button.click();

    expect(api.updateProfile).toHaveBeenCalledTimes(1);
    expect(button.disabled).toBeTrue();
    update.complete();
  });
});

function createComponent() {
  const fixture = TestBed.createComponent(ProfileComponent);
  fixture.detectChanges();
  return fixture;
}

function input(fixture: ReturnType<typeof createComponent>, controlName: string): HTMLInputElement {
  return fixture.nativeElement.querySelector(
    `input[formcontrolname="${controlName}"]`,
  ) as HTMLInputElement;
}

function setInputValue(
  fixture: ReturnType<typeof createComponent>,
  controlName: string,
  value: string,
): void {
  const formInput = input(fixture, controlName);
  formInput.value = value;
  formInput.dispatchEvent(new Event('input'));
  fixture.detectChanges();
}

function save(fixture: ReturnType<typeof createComponent>): void {
  const button = fixture.nativeElement.querySelector('button[type="submit"]') as HTMLButtonElement;
  button.click();
  fixture.detectChanges();
}

function profile(): AuthUser {
  return {
    id: 'user-1',
    name: 'Ada Lovelace',
    email: 'ada@example.com',
  };
}
