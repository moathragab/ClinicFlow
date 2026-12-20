import { CommonModule } from '@angular/common';
import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { resolveAssetUrl } from '../../core/api-config';
import { Doctor, Specialty } from '../../core/models/api.models';
import { ClinicApiService } from '../../core/services/clinic-api.service';
import { I18nService } from '../../core/services/i18n.service';
import { RealtimeService } from '../../core/services/realtime.service';
import { ToastService } from '../../core/services/toast.service';
import { GlassNumberComponent } from '../../shared/glass-number.component';
import { GlassSelectComponent, GlassSelectOption } from '../../shared/glass-select.component';

@Component({
  selector: 'app-admin-directory',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule, GlassSelectComponent, GlassNumberComponent],
  templateUrl: './admin-directory.component.html',
  styleUrl: './admin-directory.component.css'
})
export class AdminDirectoryComponent implements OnInit {
  readonly assetUrl = resolveAssetUrl;
  readonly i18n = inject(I18nService);
  private readonly api = inject(ClinicApiService);
  private readonly toast = inject(ToastService);
  private readonly realtime = inject(RealtimeService);
  private readonly destroyRef = inject(DestroyRef);

  readonly specialties = signal<Specialty[]>([]);
  readonly doctors = signal<Doctor[]>([]);
  readonly busyAvatarId = signal<string | null>(null);
  readonly creatingSpecialty = signal(false);
  readonly creatingDoctor = signal(false);

  readonly specialtyOptions = computed<GlassSelectOption[]>(() =>
    this.specialties().map((s) => ({
      value: s.id,
      label: this.i18n.isArabic() ? s.nameAr : s.name
    }))
  );

  specName = '';
  specNameAr = '';
  specSlug = '';

  docEmail = '';
  docFullName = '';
  docFullNameAr = '';
  docPassword = '';
  docSpecialtyId = '';
  docRoom = 'Room 210';
  docFee = 50;
  docBio = '';
  docBioAr = '';

  ngOnInit(): void {
    this.load();

    this.realtime.directoryChanged$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.load());
  }

  load(): void {
    this.api.getSpecialties().subscribe({
      next: (list) => {
        this.specialties.set(list);
        if (!this.docSpecialtyId && list.length > 0) this.docSpecialtyId = list[0].id;
      },
      error: () => this.toast.show(this.i18n.isArabic() ? 'تعذر تحميل التخصصات.' : 'Could not load specialties.', 'error')
    });
    this.api.getDoctors(null, undefined, true).subscribe({
      next: (list) => this.doctors.set(list),
      error: () => this.toast.show(this.i18n.isArabic() ? 'تعذر تحميل قائمة الأطباء.' : 'Could not load doctors.', 'error')
    });
  }

  addSpecialty(): void {
    if (this.creatingSpecialty()) return;
    const name = this.specName.trim();
    const slug = this.specSlug.trim().toLowerCase();
    if (!name || !slug) {
      this.toast.show(this.i18n.isArabic() ? 'يرجى إدخال اسم التخصص والمعرّف.' : 'Please enter specialty name and slug.', 'error');
      return;
    }
    if (!/^[a-z0-9-]+$/.test(slug)) {
      this.toast.show(
        this.i18n.isArabic() ? 'المعرّف يجب أن يحتوي على حروف إنجليزية صغيرة وأرقام وشرطة فقط.' : 'Slug must contain only lowercase letters, numbers, and hyphens.',
        'error'
      );
      return;
    }

    this.creatingSpecialty.set(true);
    this.api.createSpecialty(name, this.specNameAr.trim() || name, slug).subscribe({
      next: () => {
        this.creatingSpecialty.set(false);
        this.toast.show(this.i18n.isArabic() ? 'تمت إضافة التخصص.' : 'Specialty created.', 'success');
        this.specName = ''; this.specNameAr = ''; this.specSlug = '';
        this.load();
      },
      error: (err) => {
        this.creatingSpecialty.set(false);
        this.toast.show(err?.error?.detail || (this.i18n.isArabic() ? 'فشلت إضافة التخصص.' : 'Failed to create specialty.'), 'error');
      }
    });
  }

  addDoctor(): void {
    if (this.creatingDoctor()) return;
    if (!this.docEmail.trim() || !this.docFullName.trim() || !this.docSpecialtyId || !this.docRoom.trim()) {
      this.toast.show(this.i18n.isArabic() ? 'يرجى تعبئة جميع الحقول المطلوبة.' : 'Please fill all required doctor fields.', 'error');
      return;
    }
    if (this.docPassword.length < 6) {
      this.toast.show(this.i18n.isArabic() ? 'كلمة المرور يجب أن تكون 6 أحرف على الأقل.' : 'Password must be at least 6 characters.', 'error');
      return;
    }

    const bio = this.docBio.trim() || 'Board-certified specialist at ClinicFlow.';
    const bioAr = this.docBioAr.trim() || 'طبيب متخصص معتمد في عيادات ClinicFlow.';
    this.creatingDoctor.set(true);
    this.api.createDoctor({
      email: this.docEmail.trim(),
      fullName: this.docFullName.trim(),
      fullNameAr: this.docFullNameAr.trim() || this.docFullName.trim(),
      password: this.docPassword,
      specialtyId: this.docSpecialtyId,
      bio,
      bioAr,
      roomNumber: this.docRoom.trim(),
      consultationFee: this.docFee,
      yearsExperience: 8
    }).subscribe({
      next: () => {
        this.creatingDoctor.set(false);
        this.toast.show(this.i18n.isArabic() ? 'تمت إضافة الطبيب.' : 'Doctor created.', 'success');
        this.docEmail = ''; this.docFullName = ''; this.docFullNameAr = ''; this.docPassword = ''; this.docBio = ''; this.docBioAr = '';
        this.load();
      },
      error: (err) => {
        this.creatingDoctor.set(false);
        this.toast.show(err?.error?.detail || (this.i18n.isArabic() ? 'فشلت إضافة الطبيب.' : 'Failed to create doctor.'), 'error');
      }
    });
  }

  toggleActive(id: string): void {
    this.api.toggleDoctorActive(id).subscribe({
      next: () => this.load(),
      error: () => this.toast.show(this.i18n.isArabic() ? 'تعذر تحديث الحالة.' : 'Toggle failed.', 'error')
    });
  }

  uploadAvatar(id: string, event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    if (!file) return;
    if (file.size > 5 * 1024 * 1024) {
      input.value = '';
      this.toast.show(this.i18n.isArabic() ? 'الحد الأقصى لحجم الصورة 5 ميجابايت.' : 'Avatar must be 5 MB or smaller.', 'error');
      return;
    }
    this.busyAvatarId.set(id);
    this.api.uploadDoctorAvatar(id, file).subscribe({
      next: () => {
        this.busyAvatarId.set(null);
        input.value = '';
        this.toast.show(this.i18n.isArabic() ? 'تم رفع الصورة.' : 'Avatar uploaded.', 'success');
        this.load();
      },
      error: (err) => {
        this.busyAvatarId.set(null);
        input.value = '';
        this.toast.show(err?.error?.detail || (this.i18n.isArabic() ? 'فشل رفع الصورة.' : 'Upload failed.'), 'error');
      }
    });
  }

  deleteAvatar(id: string): void {
    const msg = this.i18n.isArabic() ? 'هل تريد حذف صورة الطبيب؟' : 'Remove this doctor avatar?';
    if (typeof window !== 'undefined' && !window.confirm(msg)) return;
    this.busyAvatarId.set(id);
    this.api.deleteDoctorAvatar(id).subscribe({
      next: () => {
        this.busyAvatarId.set(null);
        this.toast.show(this.i18n.isArabic() ? 'تم حذف الصورة.' : 'Avatar removed.', 'info');
        this.load();
      },
      error: (err) => {
        this.busyAvatarId.set(null);
        this.toast.show(err?.error?.detail || (this.i18n.isArabic() ? 'فشل حذف الصورة.' : 'Delete failed.'), 'error');
      }
    });
  }
}
