import { CommonModule } from '@angular/common';
import { Component, DestroyRef, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterModule } from '@angular/router';
import { Subscription } from 'rxjs';
import { Appointment, ClinicPulse, Doctor, Specialty, TimeSlot } from '../../core/models/api.models';
import { AuthService } from '../../core/services/auth.service';
import { ClinicApiService } from '../../core/services/clinic-api.service';
import { I18nService } from '../../core/services/i18n.service';
import { RealtimeService } from '../../core/services/realtime.service';
import { ToastService } from '../../core/services/toast.service';
import { GlassDatePickerComponent } from '../../shared/glass-date-picker.component';
import { QrMatrixComponent } from '../../shared/qr-matrix.component';

@Component({
  selector: 'app-patient-home',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule, GlassDatePickerComponent, QrMatrixComponent],
  templateUrl: './patient-home.component.html',
  styleUrl: './patient-home.component.css'
})
export class PatientHomeComponent implements OnInit, OnDestroy {
  readonly i18n = inject(I18nService);
  readonly auth = inject(AuthService);
  private readonly api = inject(ClinicApiService);
  private readonly toast = inject(ToastService);
  private readonly realtime = inject(RealtimeService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  readonly specialties = signal<Specialty[]>([]);
  readonly doctors = signal<Doctor[]>([]);
  readonly pulse = signal<ClinicPulse | null>(null);
  readonly selectedSpecialtyId = signal<string | null>(null);
  readonly searchTerm = signal('');
  readonly loadingDoctors = signal(true);
  readonly doctorsError = signal<string | null>(null);

  readonly todayDate = this.formatLocalDate(this.addDays(new Date(), 0));
  readonly tomorrowDate = this.formatLocalDate(this.addDays(new Date(), 1));
  readonly nextWorkdayDate = this.defaultWorkdayDate();

  readonly selectedDoctor = signal<Doctor | null>(null);
  readonly selectedDate = signal(this.nextWorkdayDate);
  readonly slots = signal<TimeSlot[]>([]);
  readonly loadingSlots = signal(false);
  readonly selectedSlot = signal<TimeSlot | null>(null);
  readonly booking = signal(false);
  readonly bookedAppointment = signal<Appointment | null>(null);
  readonly bookingHighlight = signal(false);
  reason = '';

  private searchTimer: ReturnType<typeof setTimeout> | null = null;
  private focusTimer: ReturnType<typeof setTimeout> | null = null;
  private highlightTimer: ReturnType<typeof setTimeout> | null = null;
  private routeSub: Subscription | null = null;
  private slotsReqId = 0;
  private requestedDoctorId: string | null = null;
  private shouldScrollToBooking = false;

  readonly occupancyPercent = computed(() => {
    const p = this.pulse();
    if (p) return p.occupancyPercent;
    const list = this.slots();
    if (list.length === 0) return 0;
    const open = list.filter((s) => s.isAvailable).length;
    if (open === 0) return 0;
    if (open === list.length) return 100;
    return Math.min(99, Math.max(1, Math.round((open / list.length) * 100)));
  });

  readonly pulsePathD = computed(() => {
    const lvl = this.pulse()?.loadLevel ?? 'calm';
    if (lvl === 'high') {
      return 'M0 36 L64 36 Q74 36 80 24 Q86 8 92 36 Q98 62 104 32 Q112 4 120 36 Q126 52 134 36 L194 36 Q204 36 210 22 Q216 8 222 36 Q228 60 234 32 Q242 6 250 36 Q256 50 264 36 L360 36';
    }
    if (lvl === 'moderate') {
      return 'M0 36 L68 36 Q78 36 84 26 Q90 12 96 36 Q102 56 108 34 Q116 10 124 36 Q130 48 138 36 L198 36 Q208 36 214 24 Q220 14 226 36 Q232 54 238 34 Q246 12 254 36 Q260 46 268 36 L360 36';
    }
    return 'M0 36 L72 36 Q82 36 88 28 Q94 18 100 36 Q106 50 112 35 Q120 16 128 36 Q134 44 142 36 L202 36 Q212 36 218 28 Q224 20 230 36 Q236 48 242 35 Q250 18 258 36 Q264 42 272 36 L360 36';
  });

  readonly loadLabel = computed(() => {
    const lvl = this.pulse()?.loadLevel ?? 'calm';
    const ar = this.i18n.isArabic();
    if (lvl === 'high') return ar ? 'ضغط مرتفع' : 'High Load';
    if (lvl === 'moderate') return ar ? 'ضغط متوسط' : 'Moderate Load';
    return ar ? 'إشغال هادئ' : 'Calm Load';
  });

  ngOnInit(): void {
    this.routeSub = this.route.queryParamMap.subscribe((params) => {
      const docId = params.get('doctorId');
      const specId = params.get('specialtyId');
      if (specId) {
        this.selectedSpecialtyId.set(specId);
      }
      if (docId) {
        this.requestedDoctorId = docId;
        this.shouldScrollToBooking = true;
        const matched = this.doctors().find((d) => d.id === docId);
        if (matched) {
          this.selectedSpecialtyId.set(matched.specialtyId);
          this.pickDoctor(matched);
          this.focusBookingPanel(matched.id);
        }
      }
    });

    this.api.getSpecialties().subscribe({
      next: (list) => this.specialties.set(list),
      error: () => {}
    });
    this.loadPulse();
    this.loadDoctors();

    this.realtime.pulseChanged$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((ev) => {
        this.loadPulse();
        const doc = this.selectedDoctor();
        if (doc && (!ev.doctorId || ev.doctorId === doc.id)) {
          this.loadSlots(true);
        }
      });

    this.realtime.directoryChanged$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        this.api.getSpecialties().subscribe({ next: (list) => this.specialties.set(list), error: () => {} });
        this.loadDoctors();
        this.loadPulse();
      });
  }

  ngOnDestroy(): void {
    this.routeSub?.unsubscribe();
    if (this.searchTimer) clearTimeout(this.searchTimer);
    if (this.focusTimer) clearTimeout(this.focusTimer);
    if (this.highlightTimer) clearTimeout(this.highlightTimer);
  }

  loadPulse(): void {
    this.api.getClinicPulse().subscribe({
      next: (p) => this.pulse.set(p),
      error: () => {}
    });
  }

  selectSpecialty(id: string | null): void {
    this.requestedDoctorId = null;
    this.selectedSpecialtyId.set(id);
    this.loadDoctors();
  }

  onSearchChange(term: string): void {
    this.requestedDoctorId = null;
    this.searchTerm.set(term);
    if (this.searchTimer) clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => this.loadDoctors(), 220);
  }

  loadDoctors(): void {
    if (this.doctors().length === 0) this.loadingDoctors.set(true);
    this.doctorsError.set(null);
    this.api.getDoctors(this.selectedSpecialtyId(), this.searchTerm()).subscribe({
      next: (list) => {
        this.doctors.set(list);
        this.loadingDoctors.set(false);
        if (list.length === 0) return;

        if (this.requestedDoctorId) {
          const requested = list.find((d) => d.id === this.requestedDoctorId);
          if (requested) {
            if (this.selectedSpecialtyId() !== requested.specialtyId) {
              this.selectedSpecialtyId.set(requested.specialtyId);
              this.doctors.set(list.filter((d) => d.specialtyId === requested.specialtyId));
            }
            this.pickDoctor(requested);
            if (this.shouldScrollToBooking) {
              this.shouldScrollToBooking = false;
              this.focusBookingPanel(requested.id);
            }
            return;
          }
        }

        if (!this.selectedDoctor() || !list.some((d) => d.id === this.selectedDoctor()?.id)) {
          this.pickDoctor(list[0]);
        }
      },
      error: () => {
        this.loadingDoctors.set(false);
        this.doctorsError.set(this.i18n.isArabic() ? 'تعذر تحميل قائمة الأطباء.' : 'Failed to load specialists.');
      }
    });
  }

  pickDoctor(doc: Doctor): void {
    this.selectedDoctor.set(doc);
    this.selectedSlot.set(null);
    this.loadSlots();
  }

  onDateChange(dateStr: string): void {
    this.selectedDate.set(dateStr);
    this.selectedSlot.set(null);
    this.loadSlots();
  }

  loadSlots(silent = false): void {
    const doc = this.selectedDoctor();
    if (!doc) return;
    const reqId = ++this.slotsReqId;
    if (!silent) this.loadingSlots.set(true);
    this.api.getSlots(doc.id, this.selectedDate()).subscribe({
      next: (items) => {
        if (reqId !== this.slotsReqId) return;
        this.slots.set(items);
        if (this.selectedSlot() && !items.some((s) => s.startAtUtc === this.selectedSlot()?.startAtUtc && s.isAvailable)) {
          this.selectedSlot.set(null);
        }
        this.loadingSlots.set(false);
      },
      error: () => {
        if (reqId !== this.slotsReqId) return;
        this.loadingSlots.set(false);
        if (!silent) {
          this.slots.set([]);
          this.toast.show(this.i18n.isArabic() ? 'تعذر تحميل الأوقات المتاحة.' : 'Could not load available slots.', 'error');
        }
      }
    });
  }

  bookSelectedSlot(): void {
    const doc = this.selectedDoctor();
    const slot = this.selectedSlot();
    if (!doc || !slot) return;

    this.booking.set(true);
    this.api.bookAppointment(doc.id, slot.startAtUtc, this.reason).subscribe({
      next: (appt) => {
        this.booking.set(false);
        this.bookedAppointment.set(appt);
        this.selectedSlot.set(null);
        this.reason = '';
        this.loadSlots();
        this.loadPulse();
        this.toast.show(
          this.i18n.isArabic() ? `تم تأكيد الحجز ${appt.code}` : `Appointment ${appt.code} confirmed!`,
          'success'
        );
      },
      error: (err) => {
        this.booking.set(false);
        const msg = err?.error?.detail || (this.i18n.isArabic() ? 'تعذر إتمام الحجز.' : 'Could not complete booking.');
        this.toast.show(msg, 'error');
        this.loadSlots();
      }
    });
  }

  goToAuth(): void {
    this.router.navigate(['/auth']);
  }

  private focusBookingPanel(doctorId: string): void {
    if (typeof document === 'undefined') return;
    this.bookingHighlight.set(true);
    if (this.focusTimer) clearTimeout(this.focusTimer);
    if (this.highlightTimer) clearTimeout(this.highlightTimer);
    this.focusTimer = setTimeout(() => {
      const panel = document.getElementById('booking-panel');
      panel?.scrollIntoView({ behavior: 'smooth', block: 'start' });
      const docEl = document.querySelector(`[data-doctor-id="${doctorId}"]`);
      docEl?.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
    }, 60);
    this.highlightTimer = setTimeout(() => this.bookingHighlight.set(false), 1800);
  }

  private addDays(base: Date, days: number): Date {
    const d = new Date(base.getFullYear(), base.getMonth(), base.getDate() + days);
    return d;
  }

  private formatLocalDate(d: Date): string {
    const y = d.getFullYear();
    const m = String(d.getMonth() + 1).padStart(2, '0');
    const day = String(d.getDate()).padStart(2, '0');
    return `${y}-${m}-${day}`;
  }

  private defaultWorkdayDate(): string {
    const d = this.addDays(new Date(), 1);
    while (d.getDay() === 5 || d.getDay() === 6) {
      d.setDate(d.getDate() + 1);
    }
    return this.formatLocalDate(d);
  }
}
