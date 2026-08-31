import { authGuard } from './core/auth/auth.guard';
import { routes } from './app.routes';

describe('app routes', () => {
  it('defines a guarded lazy profile route', () => {
    const profileRoute = routes.find((route) => route.path === 'profile');

    expect(profileRoute).toEqual(
      jasmine.objectContaining({
        canActivate: [authGuard],
      }),
    );
    expect(profileRoute?.loadComponent).toEqual(jasmine.any(Function));
  });
});
