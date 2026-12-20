import { CommonModule } from '@angular/common';
import { Component, DestroyRef, HostListener, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { resolveAssetUrl } from '../../core/api-config';
import { Appointment, MedicalAttachment, MedicalRecord, NotificationItem } from '../../core/models/api.models';
import { ClinicApiService } from '../../core/services/clinic-api.service';
import { I18nService } from '../../core/services/i18n.service';
import { RealtimeService } from '../../core/services/realtime.service';
import { ToastService } from '../../core/services/toast.service';
import { QrMatrixComponent } from '../../shared/qr-matrix.component';

@Component({
  selector: 'app-patient-vault',
  standalone: true,
  imports: [CommonModule, QrMatrixComponent],
  templateUrl: './patient-vault.component.html',
  styleUrl: './patient-vault.component.css'
})
export class PatientVaultComponent implements OnInit {
  readonly assetUrl = resolveAssetUrl;
  readonly i18n = inject(I18nService);
  private readonly api = inject(ClinicApiService);
  private readonly toast = inject(ToastService);
  private readonly realtime = inject(RealtimeService);
  private readonly destroyRef = inject(DestroyRef);

  readonly loading = signal(true);
  readonly busyCancelId = signal<string | null>(null);
  readonly appointments = signal<Appointment[]>([]);
  readonly records = signal<MedicalRecord[]>([]);
  readonly notifications = signal<NotificationItem[]>([]);
  readonly activeRecord = signal<MedicalRecord | null>(null);
  readonly previewImage = signal<MedicalAttachment | null>(null);

  ngOnInit(): void {
    this.loadAll();

    this.realtime.appointmentsChanged$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        this.loadAll(true);
      });

    this.realtime.recordsChanged$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        this.api.getMyRecords().subscribe({
          next: (list) => {
            this.records.set(list);
            const active = this.activeRecord();
            if (active) {
              const updated = list.find((r) => r.id === active.id);
              if (updated) this.activeRecord.set(updated);
            }
          },
          error: () => {}
        });
      });

    this.realtime.notificationsChanged$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        this.api.getMyNotifications().subscribe({ next: (list) => this.notifications.set(list), error: () => {} });
      });
  }

  @HostListener('document:keydown.escape')
  onEscape(): void {
    if (this.previewImage()) {
      this.closeImagePreview();
    } else if (this.activeRecord()) {
      this.closeRecord();
    }
  }

  loadAll(silent = false): void {
    if (!silent) this.loading.set(true);
    this.api.getMyAppointments().subscribe({
      next: (list) => {
        this.appointments.set(list);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        if (!silent) {
          this.toast.show(this.i18n.isArabic() ? 'تعذر تحميل المواعيد.' : 'Could not load appointments.', 'error');
        }
      }
    });
    this.api.getMyRecords().subscribe({
      next: (list) => {
        this.records.set(list);
        const active = this.activeRecord();
        if (active) {
          const updated = list.find((r) => r.id === active.id);
          if (updated) this.activeRecord.set(updated);
        }
      },
      error: () => {
        if (!silent) {
          this.toast.show(this.i18n.isArabic() ? 'تعذر تحميل السجلات الطبية.' : 'Could not load medical records.', 'error');
        }
      }
    });
    this.api.getMyNotifications().subscribe({ next: (list) => this.notifications.set(list), error: () => {} });
  }

  cancel(id: string): void {
    if (this.busyCancelId()) return;
    const msg = this.i18n.isArabic() ? 'هل تريد تأكيد إلغاء هذا الموعد؟' : 'Are you sure you want to cancel this appointment?';
    if (typeof window !== 'undefined' && !window.confirm(msg)) return;

    this.busyCancelId.set(id);
    this.api.updateAppointmentStatus(id, 'Cancelled').subscribe({
      next: () => {
        this.busyCancelId.set(null);
        this.toast.show(this.i18n.isArabic() ? 'تم إلغاء الموعد.' : 'Appointment cancelled.', 'info');
        this.loadAll();
      },
      error: (err) => {
        this.busyCancelId.set(null);
        this.toast.show(err?.error?.detail || (this.i18n.isArabic() ? 'تعذر الإلغاء.' : 'Could not cancel.'), 'error');
      }
    });
  }

  markRead(item: NotificationItem): void {
    if (item.isRead) return;
    this.api.markNotificationRead(item.id).subscribe({
      next: () => {
        this.notifications.update((list) => list.map((n) => (n.id === item.id ? { ...n, isRead: true } : n)));
      },
      error: () => {}
    });
  }

  markAllRead(): void {
    this.api.markAllNotificationsRead().subscribe({
      next: () => {
        this.notifications.update((list) => list.map((n) => ({ ...n, isRead: true })));
      },
      error: () => {}
    });
  }

  openRecord(record: MedicalRecord): void {
    this.activeRecord.set(record);
  }

  closeRecord(): void {
    this.activeRecord.set(null);
  }

  openAttachment(att: MedicalAttachment, event?: Event): void {
    if (event) event.stopPropagation();
    if (this.isImageAttachment(att)) {
      this.previewImage.set(att);
      return;
    }
    if (this.isSafeUrl(att.url)) {
      window.open(resolveAssetUrl(att.url), '_blank', 'noopener,noreferrer');
    }
  }

  closeImagePreview(): void {
    this.previewImage.set(null);
  }

  isImageAttachment(att: MedicalAttachment): boolean {
    return att.contentType.startsWith('image/') || /\.(png|jpe?g|webp)$/i.test(att.fileName);
  }

  private isSafeUrl(url: string): boolean {
    return url.startsWith('/api/') || url.startsWith('/uploads/') || url.startsWith('https://') || url.startsWith('http://');
  }
}
