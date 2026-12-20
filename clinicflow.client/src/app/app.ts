import { AfterViewInit, Component, ElementRef, NgZone, OnDestroy, OnInit, ViewChild, inject } from '@angular/core';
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

  @ViewChild('cursorEl') private cursorRef?: ElementRef<HTMLDivElement>;

  readonly bokehDots = Array.from({ length: 14 }, (_, idx) => ({
    left: `${(idx * 7.3 + 4) % 96}%`,
    size: `${4 + (idx % 5) * 2}px`,
    dur: `${16 + (idx % 6) * 3.5}s`,
    delay: `${-(idx * 1.9)}s`
  }));

  private cursorClassEnabled = false;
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
        this.lastEvent = event;
        if (this.rafId === null) {
          this.rafId = window.requestAnimationFrame(() => {
            this.rafId = null;
            if (this.lastEvent) this.applyPointerFrame(this.lastEvent);
          });
        }
      };

      const onLeave = () => {
        this.cursorRef?.nativeElement.classList.remove('active');
      };

      document.addEventListener('pointermove', onMove, { passive: true });
      document.addEventListener('pointerleave', onLeave, { passive: true });
      this.cleanupListeners.push(
        () => document.removeEventListener('pointermove', onMove),
        () => document.removeEventListener('pointerleave', onLeave)
      );
    });
  }

  ngOnDestroy(): void {
    for (const off of this.cleanupListeners) off();
    this.cleanupListeners = [];
    if (this.rafId !== null && typeof window !== 'undefined') {
      window.cancelAnimationFrame(this.rafId);
      this.rafId = null;
    }
    if (typeof document !== 'undefined') {
      document.documentElement.classList.remove('cf-cursor-on');
    }
  }

  private applyPointerFrame(event: PointerEvent): void {
    const target = event.target as HTMLElement | null;
    const cursorEl = this.cursorRef?.nativeElement;

    if (cursorEl && (event.pointerType === 'mouse' || event.pointerType === 'pen')) {
      const overIframe = target?.tagName === 'IFRAME' || Boolean(target?.closest('iframe'));
      if (overIframe) {
        cursorEl.classList.remove('active');
        if (this.cursorClassEnabled) {
          document.documentElement.classList.remove('cf-cursor-on');
          this.cursorClassEnabled = false;
        }
      } else {
        if (!this.cursorClassEnabled) {
          document.documentElement.classList.add('cf-cursor-on');
          this.cursorClassEnabled = true;
        }
        cursorEl.classList.add('active');
        cursorEl.style.transform = `translate3d(${event.clientX - 3}px, ${event.clientY - 3}px, 0)`;

        const isTextInput = Boolean(
          target?.closest('input:not([type="button"]):not([type="submit"]):not([type="checkbox"]):not([type="radio"]):not([type="file"]):not([type="date"]), textarea')
        );
        const isInteractive = !isTextInput && Boolean(
          target?.closest('a, button, select, label, [role="button"], [role="option"], input[type="date"], input[type="file"]')
        );
        cursorEl.classList.toggle('text-mode', isTextInput);
        cursorEl.classList.toggle('hovering', isInteractive);
      }
    }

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
