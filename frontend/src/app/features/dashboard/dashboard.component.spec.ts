import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { Subject, of, throwError } from 'rxjs';

import { AuthSessionService } from '../../core/auth/auth-session.service';
import { DashboardComponent } from './dashboard.component';

describe('DashboardComponent', () => {
  let session: jasmine.SpyObj<AuthSessionService>;
  let router: Router;

  beforeEach(() => {
    session = jasmine.createSpyObj<AuthSessionService>('AuthSessionService', ['logout']);
    session.logout.and.returnValue(of(void 0));

    TestBed.configureTestingModule({
      imports: [DashboardComponent],
      providers: [
        provideRouter([]),
        { provide: AuthSessionService, useValue: session },
      ],
    });

    router = TestBed.inject(Router);
    spyOn(router, 'navigate');
  });

  it('renders a logout button', () => {
    const fixture = TestBed.createComponent(DashboardComponent);
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('button')).not.toBeNull();
    expect(fixture.nativeElement.textContent).toContain('Log out');
  });

  it('renders a link to the profile page', () => {
    const fixture = TestBed.createComponent(DashboardComponent);
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('a[href="/profile"]')).not.toBeNull();
  });

  it('logs out and navigates to login', () => {
    const fixture = TestBed.createComponent(DashboardComponent);
    fixture.detectChanges();

    fixture.nativeElement.querySelector('button').click();

    expect(session.logout).toHaveBeenCalledTimes(1);
    expect(router.navigate).toHaveBeenCalledWith(['/login']);
  });

  it('navigates to login when logout fails', () => {
    session.logout.and.returnValue(throwError(() => new Error('network unavailable')));
    const fixture = TestBed.createComponent(DashboardComponent);
    fixture.detectChanges();

    fixture.nativeElement.querySelector('button').click();

    expect(router.navigate).toHaveBeenCalledWith(['/login']);
  });

  it('prevents duplicate logout requests while pending', () => {
    const logout = new Subject<void>();
    session.logout.and.returnValue(logout.asObservable());
    const fixture = TestBed.createComponent(DashboardComponent);
    fixture.detectChanges();
    const button = fixture.nativeElement.querySelector('button') as HTMLButtonElement;

    button.click();
    fixture.detectChanges();
    button.click();

    expect(session.logout).toHaveBeenCalledTimes(1);
    expect(button.disabled).toBeTrue();
    logout.next();
    logout.complete();
  });
});
