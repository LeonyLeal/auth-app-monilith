import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject } from '@angular/core';
import {
  AbstractControl,
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  ValidationErrors,
  ValidatorFn,
  Validators,
} from '@angular/forms';
import { finalize } from 'rxjs';
import { HlmButtonImports } from '@spartan-ng/helm/button';
import { HlmCardImports } from '@spartan-ng/helm/card';
import { HlmInputImports } from '@spartan-ng/helm/input';
import { HlmLabelImports } from '@spartan-ng/helm/label';

import {
  ApiErrorResponse,
  RegisterRequest,
  RegisterResponse,
} from '../../../core/http/api-error-response';
import { RegisterService } from './register.service';

type RegistrationForm = {
  name: FormControl<string>;
  email: FormControl<string>;
  password: FormControl<string>;
  confirmPassword: FormControl<string>;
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

const passwordMatchValidator: ValidatorFn = (
  control: AbstractControl,
): ValidationErrors | null => {
  const password = control.get('password')?.value as string | undefined;
  const confirmPassword = control.get('confirmPassword')?.value as string | undefined;

  return password !== confirmPassword ? { passwordMismatch: true } : null;
};

@Component({
  selector: 'app-register',
  imports: [
    ReactiveFormsModule,
    HlmButtonImports,
    HlmCardImports,
    HlmInputImports,
    HlmLabelImports,
  ],
  templateUrl: './register.component.html',
  styleUrl: './register.component.css',
})
export class RegisterComponent {
  private readonly registerService = inject(RegisterService);

  public readonly form = new FormGroup<RegistrationForm>(
    {
      name: new FormControl('', {
        nonNullable: true,
        validators: [trimmedRequired, trimmedMinLength(3), trimmedMaxLength(100)],
      }),
      email: new FormControl('', {
        nonNullable: true,
        validators: [trimmedRequired, trimmedEmail, trimmedMaxLength(254)],
      }),
      password: new FormControl('', {
        nonNullable: true,
        validators: [trimmedRequired, Validators.minLength(6)],
      }),
      confirmPassword: new FormControl('', {
        nonNullable: true,
        validators: [trimmedRequired],
      }),
    },
    { validators: passwordMatchValidator },
  );

  public isSubmitting = false;
  public isSuccess = false;
  public errorMessage: string | null = null;
  public registeredUser: Pick<RegisterResponse, 'id' | 'name' | 'email'> | null = null;

  public submit(): void {
    this.form.markAllAsTouched();
    this.clearServerErrors();

    if (this.form.invalid || this.isSubmitting) {
      return;
    }

    const values = this.form.getRawValue();
    const request: RegisterRequest = {
      name: values.name.trim(),
      email: values.email.trim(),
      password: values.password,
      confirmPassword: values.confirmPassword,
    };

    this.isSubmitting = true;
    this.isSuccess = false;
    this.errorMessage = null;

    this.registerService
      .register(request)
      .pipe(finalize(() => (this.isSubmitting = false)))
      .subscribe({
        next: (response) => {
          this.registeredUser = {
            id: response.id,
            name: response.name,
            email: response.email,
          };
          this.form.reset();
          this.isSuccess = true;
        },
        error: (error: HttpErrorResponse) => this.handleError(error),
      });
  }

  public hasError(controlName: keyof RegistrationForm, errorName: string): boolean {
    const control = this.form.controls[controlName];
    return control.touched && control.hasError(errorName);
  }

  public serverErrors(controlName: keyof RegistrationForm): string[] {
    const errors = this.form.controls[controlName].getError('server');
    return Array.isArray(errors) ? errors : [];
  }

  private handleError(error: HttpErrorResponse): void {
    const response = error.error as ApiErrorResponse | null;

    if (error.status === 400 && response?.errors) {
      this.applyServerErrors(response.errors);
      return;
    }

    this.errorMessage =
      error.status === 409
        ? 'Email is already registered.'
        : 'Registration could not be completed. Try again.';
  }

  private applyServerErrors(errors: Record<string, string[]>): void {
    for (const controlName of Object.keys(this.form.controls) as Array<keyof RegistrationForm>) {
      const messages = errors[controlName];
      if (messages?.length) {
        this.form.controls[controlName].setErrors({
          ...this.form.controls[controlName].errors,
          server: messages,
        });
        this.form.controls[controlName].markAsTouched();
      }
    }
  }

  private clearServerErrors(): void {
    for (const control of Object.values(this.form.controls)) {
      const errors = control.errors;
      if (!errors?.['server']) {
        continue;
      }

      const { server: _server, ...remainingErrors } = errors;
      control.setErrors(Object.keys(remainingErrors).length ? remainingErrors : null);
    }
  }
}
