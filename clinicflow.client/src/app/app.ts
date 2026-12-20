import { AfterViewInit, Component, NgZone, OnDestroy, OnInit, inject } from '@angular/core';
import { Router } from '@angular/router';
import { AuthService } from './core/services/auth.service';
import { I18nService } from './core/services/i18n.service';
import { RealtimeService } from './core/services/realtime.service';
import { ToastService } from './core/services/toast.service';

@Component({
  selector: 'app-root',
  templateUrl: './app.html',
  standalone: false,
  styleUrl: './app.css'
})
export class App implements OnInit, AfterViewInit, OnDestroy {
  readonly i18n = inject(I18nService);
  readonly auth = inject(AuthService);
  readonly toast = inject(ToastService);
  readonly realtime = inject(RealtimeService);
  private readonly router = inject(Router);
  private readonly ngZone = inject(NgZone);

  readonly bokehDots = Array.from({ length: 14 }, (_, idx) => ({
    left: `${(idx * 7.3 + 4) % 96}%`,
    size: `${4 + (idx % 5) * 2}px`,
    dur: `${16 + (idx % 6) * 3.5}s`,
    delay: `${-(idx * 1.9)}s`
  }));

  private rafId: number | null = null;
  private lastEvent: PointerEvent | null = null;
  private cleanupListeners: Array<() => void> = [];

  ngOnInit(): void {
    this.auth.loadMe().subscribe();
  }

  ngAfterViewInit(): void {
    if (typeof document === 'undefined' || typeof window === 'undefined') return;
    if (window.matchMedia?.('(prefers-reduced-motion: reduce)').matches) return;

    this.ngZone.runOutsideAngular(() => {
      const onMove = (event: PointerEvent) => {
        if (event.pointerType && event.pointerType !== 'mouse' && event.pointerType !== 'pen') return;
        this.lastEvent = event;
        if (this.rafId === null) {
          this.rafId = window.requestAnimationFrame(() => {
            this.rafId = null;
            if (this.lastEvent) this.applySpotlightFrame(this.lastEvent);
          });
        }
      };

      document.addEventListener('pointermove', onMove, { passive: true });
      this.cleanupListeners.push(() => document.removeEventListener('pointermove', onMove));
    });
  }

  ngOnDestroy(): void {
    for (const off of this.cleanupListeners) off();
    this.cleanupListeners = [];
    if (this.rafId !== null && typeof window !== 'undefined') {
      window.cancelAnimationFrame(this.rafId);
      this.rafId = null;
    }
  }

  private applySpotlightFrame(event: PointerEvent): void {
    const target = event.target as HTMLElement | null;
    const bento = target?.closest('.bento') as HTMLElement | null;
    if (bento) {
      const rect = bento.getBoundingClientRect();
      bento.style.setProperty('--mx', `${event.clientX - rect.left}px`);
      bento.style.setProperty('--my', `${event.clientY - rect.top}px`);
    }
  }

  logout(): void {
    this.auth.logout().subscribe(() => {
      this.toast.show(this.i18n.isArabic() ? 'تم تسجيل الخروج.' : 'Signed out.', 'info');
      this.router.navigate(['/']);
    });
  }
}
