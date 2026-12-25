import { CommonModule } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { Doctor, DoctorScheduleDay } from '../../core/models/api.models';
import { ClinicApiService } from '../../core/services/clinic-api.service';
import { I18nService } from '../../core/services/i18n.service';
import { ToastService } from '../../core/services/toast.service';
import { GlassNumberComponent } from '../../shared/glass-number.component';
import { GlassSelectComponent, GlassSelectOption } from '../../shared/glass-select.component';
import { GlassTimeComponent } from '../../shared/glass-time.component';

@Component({
  selector: 'app-doctor-schedule',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule, GlassSelectComponent, GlassNumberComponent, GlassTimeComponent],
  templateUrl: './doctor-schedule.component.html',
  styleUrl: './doctor-schedule.component.css'
})
export class DoctorScheduleComponent implements OnInit {
  readonly i18n = inject(I18nService);
  private readonly api = inject(ClinicApiService);
  private readonly toast = inject(ToastService);

  readonly loading = signal(true);
  readonly saving = signal(false);
  readonly portalDoctors = signal<Doctor[]>([]);
  readonly doctorId = signal<string | null>(null);
  readonly days = signal<DoctorScheduleDay[]>([]);

  readonly doctorOptions = computed<GlassSelectOption[]>(() =>
    this.portalDoctors().map((d) => ({
      value: d.id,
      label: `${this.i18n.isArabic() ? d.fullNameAr : d.fullName} · ${this.i18n.isArabic() ? d.specialtyNameAr : d.specialtyName}`
    }))
  );

  ngOnInit(): void {
    this.api.getDoctorPortalDoctors().subscribe({
      next: (docs: Doctor[]) => {
        this.portalDoctors.set(docs);
        const savedId = this.api.getSelectedPortalDoctorId();
        const mine = (savedId ? docs.find((d) => d.id === savedId) : null) ?? docs[0];
        if (!mine) {
          this.loading.set(false);
          return;
        }
        this.loadScheduleFor(mine.id);
      },
      error: () => {
        this.loading.set(false);
        this.toast.show(this.i18n.isArabic() ? 'تعذر تحميل قائمة الأطباء.' : 'Could not load doctors.', 'error');
      }
    });
  }

  onDoctorSelected(id: string | null): void {
    if (!id || id === this.doctorId()) return;
    this.api.setSelectedPortalDoctorId(id);
    this.loadScheduleFor(id);
  }

  private loadScheduleFor(id: string): void {
    this.doctorId.set(id);
    this.loading.set(true);
    this.api.getDoctorSchedule(id).subscribe({
      next: (sched) => {
        if (this.doctorId() !== id) return;
        this.days.set(sched.map((d) => ({ ...d })));
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.toast.show(this.i18n.isArabic() ? 'تعذر تحميل جدول الدوام.' : 'Could not load weekly schedule.', 'error');
      }
    });
  }

  save(): void {
    const id = this.doctorId();
    if (!id || this.saving()) return;

    const list = this.days();
    for (const d of list) {
      if (d.isWorkingDay) {
        if (!d.startTime || !d.endTime || d.endTime <= d.startTime) {
          this.toast.show(
            this.i18n.isArabic()
              ? `وقت النهاية يجب أن يكون بعد وقت البداية ليوم ${this.i18n.dayName(d.dayOfWeek)}.`
              : `End time must be after start time for ${this.i18n.dayName(d.dayOfWeek)}.`,
            'error'
          );
          return;
        }
      }
      if (d.slotMinutes < 10 || d.slotMinutes > 120) {
        this.toast.show(
          this.i18n.isArabic() ? 'مدة الموعد يجب أن تكون بين 10 و120 دقيقة.' : 'Slot duration must be between 10 and 120 minutes.',
          'error'
        );
        return;
      }
    }

    this.saving.set(true);
    this.api.updateDoctorSchedule(id, list).subscribe({
      next: (updated) => {
        this.days.set(updated.map((d) => ({ ...d })));
        this.saving.set(false);
        this.toast.show(this.i18n.isArabic() ? 'تم تحديث جدول الدوام.' : 'Weekly schedule saved.', 'success');
      },
      error: (err) => {
        this.saving.set(false);
        this.toast.show(
          err?.error?.detail || (this.i18n.isArabic() ? 'تعذر حفظ جدول الدوام.' : 'Failed to update schedule.'),
          'error'
        );
      }
    });
  }
}
