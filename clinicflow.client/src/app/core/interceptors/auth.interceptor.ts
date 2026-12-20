import { HttpClient, HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { BehaviorSubject, catchError, filter, finalize, switchMap, take, throwError } from 'rxjs';
import { getApiBaseUrl, resolveApiUrl } from '../api-config';
import { AuthService } from '../services/auth.service';

let isRefreshing = false;
const refreshDone$ = new BehaviorSubject<boolean | null>(null);

const NO_REFRESH_PATHS = [
  '/api/auth/login',
  '/api/auth/register',
  '/api/auth/google',
  '/api/auth/refresh',
  '/api/auth/logout'
];

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const http = inject(HttpClient);
  const auth = inject(AuthService);
  const router = inject(Router);

  const apiBase = getApiBaseUrl();
  const isRelativeApi = req.url.startsWith('/api');
  const isConfiguredApi = Boolean(apiBase) && req.url.startsWith(`${apiBase}/api`);
  const isApi = isRelativeApi || isConfiguredApi;
  const cloned = isApi
    ? req.clone({
        url: isRelativeApi ? resolveApiUrl(req.url) : req.url,
        withCredentials: true
      })
    : req;

  return next(cloned).pipe(
    catchError((err: unknown) => {
      if (
        !(err instanceof HttpErrorResponse) ||
        err.status !== 401 ||
        !isApi ||
        NO_REFRESH_PATHS.some((p) => cloned.url.includes(p))
      ) {
        return throwError(() => err);
      }

      if (!isRefreshing) {
        isRefreshing = true;
        refreshDone$.next(null);
        let settled = false;

        return http.post(resolveApiUrl('/api/auth/refresh'), {}, { withCredentials: true }).pipe(
          switchMap(() => {
            settled = true;
            refreshDone$.next(true);
            return next(cloned);
          }),
          catchError((refreshErr) => {
            settled = true;
            refreshDone$.next(false);
            auth.clearSession();
            const currentUrl = router.url;
            if (currentUrl.startsWith('/vault') || currentUrl.startsWith('/doctor') || currentUrl.startsWith('/admin')) {
              router.navigate(['/auth']);
            }
            return throwError(() => refreshErr);
          }),
          finalize(() => {
            if (!settled && refreshDone$.value === null) {
              refreshDone$.next(false);
            }
            isRefreshing = false;
          })
        );
      }

      return refreshDone$.pipe(
        filter((done): done is boolean => done !== null),
        take(1),
        switchMap((ok) => (ok ? next(cloned) : throwError(() => err)))
      );
    })
  );
};
