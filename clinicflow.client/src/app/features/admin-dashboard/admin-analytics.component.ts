import { CommonModule } from '@angular/common';
import { Component, DestroyRef, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { AdminAnalytics, Appointment, HealthStatus } from '../../core/models/api.models';
import { ClinicApiService } from '../../core/services/clinic-api.service';
import { I18nService } from '../../core/services/i18n.service';
import { RealtimeService } from '../../core/services/realtime.service';
import { ToastService } from '../../core/services/toast.service';

@Component({
  selector: 'app-admin-analytics',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule],
  templateUrl: './admin-analytics.component.html',
  styleUrl: './admin-analytics.component.css'
})
export class AdminAnalyticsComponent implements OnInit, OnDestroy {
  readonly i18n = inject(I18nService);
  private readonly api = inject(ClinicApiService);
  private readonly toast = inject(ToastService);
  private readonly realtime = inject(RealtimeService);
  private readonly destroyRef = inject(DestroyRef);

  readonly analytics = signal<AdminAnalytics | null>(null);
  readonly health = signal<HealthStatus | null>(null);
  readonly appointments = signal<Appointment[]>([]);
  readonly checkingIn = signal(false);
  checkInCode = '';
  search = '';

  readonly maxSpecialtyCount = computed(() => {
    const list = this.analytics()?.bySpecialty ?? [];
    return list.reduce((max, item) => Math.max(max, item.count), 1);
  });

  private searchTimer: ReturnType<typeof setTimeout> | null = null;

  ngOnInit(): void {
    this.loadDashboard();

    this.realtime.appointmentsChanged$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.loadDashboard());

    this.realtime.directoryChanged$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.loadDashboard());
  }

  ngOnDestroy(): void {
    if (this.searchTimer) clearTimeout(this.searchTimer);
  }

  onSearchChange(): void {
    if (this.searchTimer) clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => this.loadAppointments(), 220);
  }

  loadDashboard(): void {
    this.api.getAdminAnalytics().subscribe({ next: (a) => this.analytics.set(a), error: () => {} });
    this.api.getHealth().subscribe({ next: (h) => this.health.set(h), error: () => {} });
    this.loadAppointments();
  }

  loadAppointments(): void {
    this.api.getAllAppointments(this.search).subscribe({ next: (list) => this.appointments.set(list), error: () => {} });
  }

  checkIn(): void {
    if (!this.checkInCode.trim() || this.checkingIn()) return;
    this.checkingIn.set(true);
    this.api.checkInByCode(this.checkInCode).subscribe({
      next: (res) => {
        this.checkingIn.set(false);
        this.toast.show(
          this.i18n.isArabic() ? `تم تسجيل حضور ${res.code}` : `Checked in ${res.code}`,
          'success'
        );
        this.checkInCode = '';
        this.loadDashboard();
      },
      error: (err) => {
        this.checkingIn.set(false);
        this.toast.show(
          err?.error?.detail || (this.i18n.isArabic() ? 'فشل تسجيل الحضور.' : 'Check-in failed.'),
          'error'
        );
      }
    });
  }
}
