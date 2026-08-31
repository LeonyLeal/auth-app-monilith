import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject } from '@angular/core';
import {
  AbstractControl,
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  ValidationErrors,
  ValidatorFn,
  Validators,
} from '@angular/forms';
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmCardImports } from '@spartan-ng/helm/card';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmLabelImports } from '@spartan-ng/helm/label';

import { AuthSessionService } from '../../core/auth/auth-session.service';
import { ProfileApiService } from './profile-api.service';

type ProfileForm = {
  name: FormControl<string>;
  email: FormControl<string>;
  currentPassword: FormControl<string>;
  newPassword: FormControl<string>;
  confirmNewPassword: FormControl<string>;
};

type ProfileControlName = keyof ProfileForm;

type ValidationErrorResponse = {
  errors?: Record<string, unknown>;
};

const passwordGroupValidator: ValidatorFn = (
  control: AbstractControl,
): ValidationErrors | null => {
  const currentPassword = control.get('currentPassword')?.value as string | undefined;
  const newPassword = control.get('newPassword')?.value as string | undefined;
  const confirmNewPassword = control.get('confirmNewPassword')?.value as string | undefined;
  const passwords = [currentPassword, newPassword, confirmNewPassword];

  if (passwords.every((password) => password === '')) {
    return null;
  }

  if (passwords.some((password) => password === '')) {
    return { incompletePasswordGroup: true };
  }

  return newPassword === confirmNewPassword ? null : { passwordMismatch: true };
};

const trimmedRequired: ValidatorFn = (control: AbstractControl): ValidationErrors | null =>
  control.value.trim().length === 0 ? { required: true } : null;

const trimmedMinLength = (requiredLength: number): ValidatorFn =>
  (control: AbstractControl): ValidationErrors | null => {
    const actualLength = control.value.trim().length;
    return actualLength > 0 && actualLength < requiredLength
      ? { minlength: { requiredLength, actualLength } }
      : null;
  };

const trimmedMaxLength = (requiredLength: number): ValidatorFn =>
  (control: AbstractControl): ValidationErrors | null => {
    const actualLength = control.value.trim().length;
    return actualLength > requiredLength
      ? { maxlength: { requiredLength, actualLength } }
      : null;
  };

const trimmedEmail: ValidatorFn = (control: AbstractControl): ValidationErrors | null =>
  control.value.trim().length === 0
    ? null
    : Validators.email({ value: control.value.trim() } as AbstractControl);

const optionalTrimmedRequired: ValidatorFn = (control: AbstractControl): ValidationErrors | null =>
  control.value === '' ? null : trimmedRequired(control);

@Component({
  selector: 'app-profile',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    HlmButtonImports,
    HlmCardImports,
    HlmInputImports,
    HlmLabelImports,
  ],
  templateUrl: './profile.component.html',
  styleUrl: './profile.component.css',
})
export class ProfileComponent implements OnInit {
  private readonly api = inject(ProfileApiService);
  private readonly session = inject(AuthSessionService);

  public readonly form = new FormGroup<ProfileForm>(
    {
      name: new FormControl('', {
        nonNullable: true,
        validators: [trimmedRequired, trimmedMinLength(3), trimmedMaxLength(100)],
      }),
      email: new FormControl('', {
        nonNullable: true,
        validators: [trimmedRequired, trimmedEmail, trimmedMaxLength(254)],
      }),
      currentPassword: new FormControl('', { nonNullable: true }),
      newPassword: new FormControl('', {
        nonNullable: true,
        validators: [optionalTrimmedRequired, trimmedMinLength(6)],
      }),
      confirmNewPassword: new FormControl('', { nonNullable: true }),
    },
    { validators: passwordGroupValidator },
  );
  public isLoading = false;
  public isSaving = false;
  public loadError: string | null = null;
  public errorMessage: string | null = null;
  public successMessage: string | null = null;

  public ngOnInit(): void {
    this.loadProfile();
  }

  public loadProfile(): void {
    this.isLoading = true;
    this.loadError = null;

    this.api
      .getProfile()
      .pipe(finalize(() => (this.isLoading = false)))
      .subscribe({
        next: (profile) => this.form.patchValue({ name: profile.name, email: profile.email }),
        error: () => (this.loadError = 'Unable to load your profile. Please try again.'),
      });
  }

  public submit(): void {
    this.clearServerErrors();
    this.form.markAllAsTouched();

    if (this.form.invalid || this.isSaving) {
      return;
    }

    this.isSaving = true;
    this.errorMessage = null;
    this.successMessage = null;

    this.api
      .updateProfile(this.form.getRawValue())
      .pipe(finalize(() => (this.isSaving = false)))
      .subscribe({
        next: (profile) => {
          this.session.updateUser(profile);
          this.form.patchValue({ name: profile.name, email: profile.email });
          this.form.controls.currentPassword.reset('');
          this.form.controls.newPassword.reset('');
          this.form.controls.confirmNewPassword.reset('');
          this.successMessage = 'Your profile has been updated.';
        },
        error: (error: unknown) => this.handleSaveError(error),
      });
  }

  public hasError(controlName: ProfileControlName, errorName: string): boolean {
    const control = this.form.controls[controlName];
    return control.touched && control.hasError(errorName);
  }

  public serverErrors(controlName: ProfileControlName): string[] {
    const errors = this.form.controls[controlName].getError('server');
    return Array.isArray(errors) ? errors : [];
  }

  private handleSaveError(error: unknown): void {
    if (error instanceof HttpErrorResponse && error.status === 400 && this.applyValidationErrors(error.error)) {
      return;
    }

    this.errorMessage = 'Unable to update your profile. Please try again.';
  }

  private applyValidationErrors(error: unknown): boolean {
    const errors = (error as ValidationErrorResponse | null)?.errors;
    if (!errors || typeof errors !== 'object') {
      return false;
    }

    let hasValidationError = false;
    for (const controlName of Object.keys(this.form.controls) as ProfileControlName[]) {
      const messages = errors[controlName];
      if (!Array.isArray(messages) || !messages.every((message) => typeof message === 'string')) {
        continue;
      }

      const safeMessages = messages.filter((message) => message.length > 0);
      if (safeMessages.length === 0) {
        continue;
      }

      const control = this.form.controls[controlName];
      control.setErrors({ ...control.errors, server: safeMessages });
      control.markAsTouched();
      hasValidationError = true;
    }

    return hasValidationError;
  }

  private clearServerErrors(): void {
    for (const control of Object.values(this.form.controls)) {
      const errors = control.errors;
      if (!errors?.['server']) {
        continue;
      }

      const { server: _server, ...remainingErrors } = errors;
      control.setErrors(Object.keys(remainingErrors).length > 0 ? remainingErrors : null);
    }
  }
}
