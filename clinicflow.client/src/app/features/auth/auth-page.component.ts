import { CommonModule } from '@angular/common';
import { Component, ElementRef, NgZone, OnDestroy, OnInit, ViewChild, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthUser } from '../../core/models/api.models';
import { AuthService } from '../../core/services/auth.service';
import { I18nService } from '../../core/services/i18n.service';
import { ToastService } from '../../core/services/toast.service';

interface GoogleAccountsId {
  initialize(config: { client_id: string; callback: (response: { credential?: string }) => void }): void;
  renderButton(parent: HTMLElement, options: Record<string, unknown>): void;
}

@Component({
  selector: 'app-auth-page',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './auth-page.component.html',
  styleUrl: './auth-page.component.css'
})
export class AuthPageComponent implements OnInit, OnDestroy {
  readonly i18n = inject(I18nService);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);
  private readonly router = inject(Router);
  private readonly ngZone = inject(NgZone);

  @ViewChild('googleBtnSlot') googleBtnSlot?: ElementRef<HTMLDivElement>;

  readonly mode = signal<'login' | 'register'>('login');
  readonly submitting = signal(false);
  readonly errorMsg = signal<string | null>(null);
  readonly googleEnabled = signal(false);
  readonly showGoogleHint = signal(false);

  fullName = '';
  email = '';
  password = '';

  private destroyed = false;
  private renderTimer: ReturnType<typeof setTimeout> | null = null;

  ngOnInit(): void {
    this.auth.getGoogleConfig().subscribe((cfg) => {
      if (this.destroyed) return;
      if (cfg.enabled && cfg.clientId) {
        this.googleEnabled.set(true);
        this.loadAndRenderGoogleButton(cfg.clientId);
      }
    });
  }

  ngOnDestroy(): void {
    this.destroyed = true;
    if (this.renderTimer) clearTimeout(this.renderTimer);
  }

  fillDemo(email: string, password: string): void {
    this.mode.set('login');
    this.email = email;
    this.password = password;
    this.errorMsg.set(null);
  }

  submit(): void {
    if (this.submitting()) return;
    this.errorMsg.set(null);

    const trimmedEmail = this.email.trim();
    if (!trimmedEmail || !this.password) {
      this.errorMsg.set(this.i18n.isArabic() ? 'يرجى إدخال البريد وكلمة المرور.' : 'Please enter email and password.');
      return;
    }

    if (this.mode() === 'register') {
      if (this.fullName.trim().length < 2) {
        this.errorMsg.set(this.i18n.isArabic() ? 'يرجى إدخال الاسم الكامل (حرفان على الأقل).' : 'Please enter your full name (at least 2 characters).');
        return;
      }
      if (this.password.length < 6) {
        this.errorMsg.set(this.i18n.isArabic() ? 'كلمة المرور يجب أن تكون 6 أحرف على الأقل.' : 'Password must be at least 6 characters.');
        return;
      }
    }

    this.submitting.set(true);
    const req$ = this.mode() === 'login'
      ? this.auth.login(trimmedEmail, this.password)
      : this.auth.register(trimmedEmail, this.fullName.trim(), this.password);

    req$.subscribe({
      next: (user) => this.handleAuthSuccess(user),
      error: (err) => {
        this.submitting.set(false);
        const firstFieldErr = err?.error?.errors
          ? Object.values(err.error.errors as Record<string, string[]>).flat()[0]
          : null;
        const detail =
          err?.error?.detail ||
          firstFieldErr ||
          err?.error?.title ||
          (this.i18n.isArabic() ? 'فشل التحقق من البيانات.' : 'Authentication failed.');
        this.errorMsg.set(detail);
      }
    });
  }

  private handleAuthSuccess(user: AuthUser): void {
    this.submitting.set(false);
    this.toast.show(
      this.i18n.isArabic() ? `مرحباً، ${user.fullName}` : `Welcome, ${user.fullName}`,
      'success'
    );
    if (user.role === 'Admin') {
      this.router.navigate(['/admin']);
    } else if (user.role === 'Doctor') {
      this.router.navigate(['/doctor']);
    } else {
      this.router.navigate(['/']);
    }
  }

  private loadAndRenderGoogleButton(clientId: string): void {
    const win = window as unknown as { google?: { accounts?: { id?: GoogleAccountsId } } };
    if (win.google?.accounts?.id) {
      this.initGoogleButton(win.google.accounts.id, clientId);
      return;
    }

    const existing = document.querySelector<HTMLScriptElement>('script[src="https://accounts.google.com/gsi/client"]');
    const onLoad = () => {
      if (this.destroyed) return;
      const gis = (window as unknown as { google?: { accounts?: { id?: GoogleAccountsId } } }).google?.accounts?.id;
      if (gis) this.initGoogleButton(gis, clientId);
    };

    if (existing) {
      existing.addEventListener('load', onLoad, { once: true });
      return;
    }

    const script = document.createElement('script');
    script.src = 'https://accounts.google.com/gsi/client';
    script.async = true;
    script.defer = true;
    script.addEventListener('load', onLoad, { once: true });
    document.head.appendChild(script);
  }

  private initGoogleButton(gis: GoogleAccountsId, clientId: string): void {
    gis.initialize({
      client_id: clientId,
      callback: (res) => {
        if (!res.credential || this.destroyed) return;
        this.ngZone.run(() => {
          this.submitting.set(true);
          this.errorMsg.set(null);
          this.auth.googleLogin(res.credential!).subscribe({
            next: (user) => this.handleAuthSuccess(user),
            error: () => {
              this.submitting.set(false);
              this.errorMsg.set(this.i18n.isArabic() ? 'فشل تسجيل الدخول عبر Google.' : 'Google Sign-In failed.');
            }
          });
        });
      }
    });

    this.renderTimer = setTimeout(() => {
      if (this.destroyed) return;
      const slot = this.googleBtnSlot?.nativeElement;
      if (slot) {
        const w = Math.min(320, Math.max(220, slot.parentElement?.clientWidth ? slot.parentElement.clientWidth - 16 : 300));
        gis.renderButton(slot, {
          theme: 'filled_black',
          size: 'large',
          shape: 'pill',
          width: w
        });
      }
    }, 0);
  }
}
