import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { map } from 'rxjs';
import { AuthService } from '../services/auth.service';

export const authGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);

  if (auth.initialized()) {
    return auth.isAuthenticated() ? true : router.createUrlTree(['/auth']);
  }

  return auth.loadMe().pipe(
    map((user) => (user ? true : router.createUrlTree(['/auth'])))
  );
};

export function roleGuard(allowedRoles: string[]): CanActivateFn {
  return () => {
    const auth = inject(AuthService);
    const router = inject(Router);

    const check = (role?: string) => {
      if (!role) return router.createUrlTree(['/auth']);
      if (allowedRoles.includes(role)) return true;
      if (role === 'Admin') return router.createUrlTree(['/admin']);
      if (role === 'Doctor') return router.createUrlTree(['/doctor']);
      return router.createUrlTree(['/']);
    };

    if (auth.initialized()) {
      return check(auth.user()?.role);
    }

    return auth.loadMe().pipe(map((user) => check(user?.role)));
  };
}
