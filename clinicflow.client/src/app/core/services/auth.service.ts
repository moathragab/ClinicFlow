import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, catchError, finalize, of, shareReplay, tap } from 'rxjs';
import { AuthUser, GoogleConfig } from '../models/api.models';
import { ClinicApiService } from './clinic-api.service';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly api = inject(ClinicApiService);
  private meInFlight$: Observable<AuthUser | null> | null = null;

  readonly user = signal<AuthUser | null>(null);
  readonly initialized = signal(false);

  readonly isAuthenticated = computed(() => this.user() !== null);
  readonly isPatient = computed(() => this.user()?.role === 'Patient');
  readonly isDoctor = computed(() => this.user()?.role === 'Doctor');
  readonly isAdmin = computed(() => this.user()?.role === 'Admin');

  loadMe(): Observable<AuthUser | null> {
    if (this.meInFlight$) {
      return this.meInFlight$;
    }

    const req$ = this.http.get<AuthUser>('/api/auth/me').pipe(
      tap((u) => {
        this.user.set(u);
        this.initialized.set(true);
      }),
      catchError(() => {
        this.user.set(null);
        this.initialized.set(true);
        return of(null);
      }),
      finalize(() => {
        this.meInFlight$ = null;
      }),
      shareReplay(1)
    );
    this.meInFlight$ = req$;
    return req$;
  }

  login(email: string, password: string): Observable<AuthUser> {
    this.resetUserState();
    return this.http
      .post<AuthUser>('/api/auth/login', { email, password })
      .pipe(
        tap((u) => {
          this.api.clearCache();
          this.user.set(u);
          this.initialized.set(true);
        })
      );
  }

  register(email: string, fullName: string, password: string): Observable<AuthUser> {
    this.resetUserState();
    return this.http
      .post<AuthUser>('/api/auth/register', { email, fullName, password })
      .pipe(
        tap((u) => {
          this.api.clearCache();
          this.user.set(u);
          this.initialized.set(true);
        })
      );
  }

  getGoogleConfig(): Observable<GoogleConfig> {
    return this.http.get<GoogleConfig>('/api/auth/google-config').pipe(
      catchError(() => of({ enabled: false, clientId: null }))
    );
  }

  googleLogin(idToken: string): Observable<AuthUser> {
    this.resetUserState();
    return this.http
      .post<AuthUser>('/api/auth/google', { idToken })
      .pipe(
        tap((u) => {
          this.api.clearCache();
          this.user.set(u);
          this.initialized.set(true);
        })
      );
  }

  logout(): Observable<void> {
    this.resetUserState();
    return this.http.post<void>('/api/auth/logout', {}).pipe(
      tap(() => {
        this.api.clearCache();
        this.user.set(null);
      }),
      catchError(() => {
        this.api.clearCache();
        this.user.set(null);
        return of(void 0);
      })
    );
  }

  clearSession(): void {
    this.resetUserState();
    this.user.set(null);
  }

  private resetUserState(): void {
    this.api.clearCache();
    this.clearPortalDoctorStorage();
  }

  private clearPortalDoctorStorage(): void {
    try {
      sessionStorage.removeItem('cf_doctor_portal_id');
    } catch {
      // Ignore storage errors
    }
  }
}
