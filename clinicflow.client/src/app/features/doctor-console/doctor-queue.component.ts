import { CommonModule } from '@angular/common';
import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { resolveAssetUrl } from '../../core/api-config';
import { Appointment, Doctor, MedicalAttachment, MedicalRecord, PrescriptionInput } from '../../core/models/api.models';
import { ClinicApiService } from '../../core/services/clinic-api.service';
import { I18nService } from '../../core/services/i18n.service';
import { RealtimeService } from '../../core/services/realtime.service';
import { ToastService } from '../../core/services/toast.service';
import { GlassNumberComponent } from '../../shared/glass-number.component';
import { GlassSelectComponent, GlassSelectOption } from '../../shared/glass-select.component';

@Component({
  selector: 'app-doctor-queue',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule, GlassSelectComponent, GlassNumberComponent],
  templateUrl: './doctor-queue.component.html',
  styleUrl: './doctor-queue.component.css'
})
export class DoctorQueueComponent implements OnInit {
  readonly assetUrl = resolveAssetUrl;
  readonly i18n = inject(I18nService);
  private readonly api = inject(ClinicApiService);
  private readonly toast = inject(ToastService);
  private readonly realtime = inject(RealtimeService);
  private readonly destroyRef = inject(DestroyRef);

  readonly loading = signal(true);
  readonly loadingRecord = signal(false);
  readonly portalDoctors = signal<Doctor[]>([]);
  readonly activeDoctor = signal<Doctor | null>(null);
  readonly pendingDoctor = signal<Doctor | null>(null);
  readonly confirmedDoctor = signal(false);
  readonly pickerSearch = signal('');

  readonly queue = signal<Appointment[]>([]);
  readonly records = signal<MedicalRecord[]>([]);
  readonly recordSearch = signal('');
  readonly selected = signal<Appointment | null>(null);
  readonly activeRecord = signal<MedicalRecord | null>(null);
  readonly savingRecord = signal(false);
  readonly uploadingAttachment = signal(false);
  readonly deletingAttachmentId = signal<string | null>(null);
  readonly lastSavedRecordId = signal<string | null>(null);
  readonly uploadedAttachments = signal<MedicalAttachment[]>([]);
  readonly prescriptions = signal<PrescriptionInput[]>([]);

  formDirty = false;
  diagnosis = '';
  clinicalNotes = '';
  bloodPressure = '120/80';
  heartRateBpm: number | null = 72;
  temperatureC: number | null = 36.8;

  readonly recordsByAppointmentId = computed(() => {
    const map = new Map<string, MedicalRecord>();
    for (const r of this.records()) {
      map.set(r.appointmentId, r);
    }
    return map;
  });

  readonly filteredRecords = computed(() => {
    const q = this.recordSearch().trim().toLowerCase();
    const list = this.records();
    if (!q) return list;
    return list.filter(
      (r) =>
        r.appointmentCode.toLowerCase().includes(q) ||
        r.patientName.toLowerCase().includes(q) ||
        r.diagnosis.toLowerCase().includes(q)
    );
  });

  readonly editingTarget = computed(() => {
    const appt = this.selected();
    if (appt) {
      return { appointmentId: appt.id, code: appt.code, patientName: appt.patientName };
    }
    const rec = this.activeRecord();
    if (rec) {
      return { appointmentId: rec.appointmentId, code: rec.appointmentCode, patientName: rec.patientName };
    }
    return null;
  });

  readonly filteredPortalDoctors = computed(() => {
    const q = this.pickerSearch().trim().toLowerCase();
    const list = this.portalDoctors();
    if (!q) return list;
    return list.filter(
      (d) =>
        d.fullName.toLowerCase().includes(q) ||
        d.fullNameAr.toLowerCase().includes(q) ||
        d.specialtyName.toLowerCase().includes(q) ||
        d.specialtyNameAr.toLowerCase().includes(q) ||
        d.roomNumber.toLowerCase().includes(q)
    );
  });

  readonly doctorSelectOptions = computed<GlassSelectOption[]>(() =>
    this.portalDoctors().map((d) => ({
      value: d.id,
      label: `${this.i18n.isArabic() ? d.fullNameAr : d.fullName} · ${this.i18n.isArabic() ? d.specialtyNameAr : d.specialtyName}`
    }))
  );

  readonly checkedInCount = computed(() => this.queue().filter((a) => a.status === 'CheckedIn').length);
  readonly completedCount = computed(() => this.queue().filter((a) => a.status === 'Completed').length);
  readonly waitingCount = computed(() => this.queue().filter((a) => a.status === 'Pending' || a.status === 'Confirmed').length);

  ngOnInit(): void {
    this.realtime.appointmentsChanged$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((ev) => {
        if (!this.confirmedDoctor()) return;
        const activeId = this.activeDoctor()?.id;
        if (activeId && ev.doctorId && ev.doctorId !== activeId) return;
        this.loadQueue(true);
      });

    this.realtime.recordsChanged$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((ev) => {
        if (!this.confirmedDoctor()) return;
        const activeId = this.activeDoctor()?.id;
        if (activeId && ev.doctorId && ev.doctorId !== activeId) return;
        this.loadRecords(activeId);
      });

    this.api.getDoctorPortalDoctors().subscribe({
      next: (docs) => {
        this.portalDoctors.set(docs);
        if (docs.length === 0) {
          this.confirmedDoctor.set(true);
          this.loading.set(false);
          return;
        }
        if (docs.length === 1) {
          this.confirmPortalDoctor(docs[0]);
          return;
        }

        const savedId = this.api.getSelectedPortalDoctorId();
        const saved = savedId ? docs.find((d) => d.id === savedId) ?? null : null;
        if (saved) {
          this.confirmPortalDoctor(saved);
        } else {
          this.pendingDoctor.set(docs[0]);
          this.confirmedDoctor.set(false);
          this.loading.set(false);
        }
      },
      error: () => {
        this.confirmedDoctor.set(true);
        this.loadQueue();
      }
    });
  }

  chooseCandidate(doc: Doctor): void {
    this.pendingDoctor.set(doc);
  }

  confirmPortalDoctor(doc: Doctor | null): void {
    if (!doc) return;
    this.activeDoctor.set(doc);
    this.pendingDoctor.set(doc);
    this.api.setSelectedPortalDoctorId(doc.id);
    this.confirmedDoctor.set(true);
    this.selected.set(null);
    this.resetRecordForm();
    this.loadQueue();
  }

  onQuickSwitchDoctor(doctorId: string | null): void {
    if (!doctorId) return;
    const match = this.portalDoctors().find((d) => d.id === doctorId);
    if (match) {
      this.confirmPortalDoctor(match);
    }
  }

  openDoctorSwitcher(): void {
    this.pendingDoctor.set(this.activeDoctor() ?? this.portalDoctors()[0] ?? null);
    this.confirmedDoctor.set(false);
  }

  loadQueue(silent = false): void {
    if (!silent) this.loading.set(true);
    const doctorId = this.activeDoctor()?.id;
    this.loadRecords(doctorId);
    this.api.getDoctorQueue(doctorId).subscribe({
      next: (list) => {
        if (this.activeDoctor()?.id !== doctorId) return;
        this.queue.set(list);
        this.loading.set(false);
        const currentSelected = this.selected();
        if (currentSelected) {
          const refreshed = list.find((a) => a.id === currentSelected.id) ?? null;
          if (refreshed) {
            this.selected.set(refreshed);
          } else if (!this.formDirty) {
            this.selected.set(null);
            this.resetRecordForm();
          }
        } else if (list.length > 0 && !this.activeRecord()) {
          this.selectAppointment(list[0]);
        }
      },
      error: () => {
        if (this.activeDoctor()?.id !== doctorId) return;
        this.loading.set(false);
        if (!silent) {
          this.toast.show(this.i18n.isArabic() ? 'تعذر تحميل قائمة المواعيد.' : 'Could not load doctor queue.', 'error');
        }
      }
    });
  }

  loadRecords(doctorId?: string | null): void {
    this.api.getDoctorRecords(doctorId).subscribe({
      next: (list) => {
        if (this.activeDoctor()?.id !== doctorId) return;
        this.records.set(list);
        const currentAppt = this.selected();
        if (currentAppt && !this.formDirty) {
          const match = list.find((r) => r.appointmentId === currentAppt.id);
          if (match) {
            this.populateFormFromRecord(match);
          }
        }
      },
      error: () => {
        // Keep queue interactive even if records list fails
      }
    });
  }

  hasRecord(appointmentId: string): boolean {
    return this.recordsByAppointmentId().has(appointmentId);
  }

  selectAppointment(a: Appointment): void {
    this.selected.set(a);
    const existing = this.recordsByAppointmentId().get(a.id);
    if (existing) {
      this.populateFormFromRecord(existing);
      return;
    }

    this.resetRecordForm();
    this.loadingRecord.set(true);
    this.api.getRecordByAppointment(a.id).subscribe({
      next: (rec) => {
        this.loadingRecord.set(false);
        if (this.selected()?.id !== a.id) return;
        if (rec) {
          this.upsertLocalRecordList(rec);
          this.populateFormFromRecord(rec);
        }
      },
      error: () => this.loadingRecord.set(false)
    });
  }

  editSavedRecord(rec: MedicalRecord): void {
    const matchingAppt = this.queue().find((a) => a.id === rec.appointmentId) ?? null;
    this.selected.set(matchingAppt);
    this.populateFormFromRecord(rec);
    if (typeof document !== 'undefined') {
      document.getElementById('consult-panel')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
    }
  }

  private populateFormFromRecord(rec: MedicalRecord): void {
    this.formDirty = false;
    this.activeRecord.set(rec);
    this.lastSavedRecordId.set(rec.id);
    this.diagnosis = rec.diagnosis;
    this.clinicalNotes = rec.clinicalNotes ?? '';
    this.bloodPressure = rec.bloodPressure ?? '';
    this.heartRateBpm = rec.heartRateBpm;
    this.temperatureC = rec.temperatureC;
    this.prescriptions.set(
      (rec.prescriptions ?? []).map((p) => ({
        medicationName: p.medicationName,
        dosage: p.dosage,
        frequency: p.frequency,
        durationDays: p.durationDays
      }))
    );
    this.uploadedAttachments.set([...(rec.attachments ?? [])]);
  }

  private resetRecordForm(): void {
    this.formDirty = false;
    this.activeRecord.set(null);
    this.lastSavedRecordId.set(null);
    this.diagnosis = '';
    this.clinicalNotes = '';
    this.bloodPressure = '120/80';
    this.heartRateBpm = 72;
    this.temperatureC = 36.8;
    this.prescriptions.set([]);
    this.uploadedAttachments.set([]);
  }

  private upsertLocalRecordList(rec: MedicalRecord): void {
    this.records.update((list) => {
      const idx = list.findIndex((r) => r.id === rec.id);
      if (idx === -1) return [rec, ...list];
      const next = [...list];
      next[idx] = rec;
      return next;
    });
  }

  setStatus(id: string, status: string): void {
    this.api.updateAppointmentStatus(id, status).subscribe({
      next: () => {
        this.toast.show(
          this.i18n.isArabic() ? `تم تحديث الحالة إلى ${this.i18n.statusLabel(status)}` : `Status updated to ${this.i18n.statusLabel(status)}`,
          'success'
        );
        this.loadQueue();
      },
      error: (err) => this.toast.show(
        err?.error?.detail || (this.i18n.isArabic() ? 'تعذر تحديث الحالة.' : 'Update failed.'),
        'error'
      )
    });
  }

  addRx(): void {
    this.formDirty = true;
    this.prescriptions.update((list) => [
      ...list,
      { medicationName: '', dosage: '', frequency: '2x daily', durationDays: 7 }
    ]);
  }

  removeRx(index: number): void {
    this.formDirty = true;
    this.prescriptions.update((list) => list.filter((_, i) => i !== index));
  }

  saveRecord(): void {
    const target = this.editingTarget();
    if (!target || !this.diagnosis.trim()) return;

    const filledRx = this.prescriptions().filter((r) => r.medicationName.trim().length > 0);
    const incompleteRx = filledRx.some((r) => !r.dosage.trim() || !r.frequency.trim() || (r.durationDays ?? 0) < 1);
    if (incompleteRx) {
      this.toast.show(
        this.i18n.isArabic()
          ? 'يرجى إدخال الجرعة والتكرار ومدة الأيام لكل دواء.'
          : 'Please enter dosage, frequency, and duration for each medication.',
        'error'
      );
      return;
    }

    const wasEditing = this.lastSavedRecordId() !== null;
    this.savingRecord.set(true);

    this.api
      .upsertMedicalRecord({
        appointmentId: target.appointmentId,
        diagnosis: this.diagnosis.trim(),
        clinicalNotes: this.clinicalNotes.trim() || null,
        bloodPressure: this.bloodPressure.trim() || null,
        heartRateBpm: this.heartRateBpm,
        temperatureC: this.temperatureC,
        prescriptions: filledRx.map((r) => ({
          medicationName: r.medicationName.trim(),
          dosage: r.dosage.trim(),
          frequency: r.frequency.trim(),
          durationDays: r.durationDays
        }))
      })
      .subscribe({
        next: (rec) => {
          this.savingRecord.set(false);
          this.upsertLocalRecordList(rec);
          this.populateFormFromRecord(rec);
          this.toast.show(
            wasEditing
              ? (this.i18n.isArabic() ? 'تم تحديث السجل الطبي بنجاح.' : 'Medical record updated.')
              : (this.i18n.isArabic() ? 'تم حفظ السجل الطبي بنجاح.' : 'Medical record saved.'),
            'success'
          );
          this.loadQueue();
        },
        error: (err) => {
          this.savingRecord.set(false);
          this.toast.show(
            err?.error?.detail || (this.i18n.isArabic() ? 'فشل حفظ السجل الطبي.' : 'Failed to save record.'),
            'error'
          );
        }
      });
  }

  onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    const recordId = this.lastSavedRecordId();
    if (!file || !recordId) return;

    if (file.size > 10 * 1024 * 1024) {
      input.value = '';
      this.toast.show(
        this.i18n.isArabic() ? 'الحد الأقصى لحجم الملف 10 ميجابايت.' : 'File size must not exceed 10 MB.',
        'error'
      );
      return;
    }

    this.uploadingAttachment.set(true);
    this.api.uploadRecordAttachment(recordId, file).subscribe({
      next: (att) => {
        this.uploadingAttachment.set(false);
        this.uploadedAttachments.update((list) => [...list, att]);
        this.records.update((list) =>
          list.map((r) => (r.id === recordId ? { ...r, attachments: [...r.attachments, att] } : r))
        );
        input.value = '';
        this.toast.show(
          this.i18n.isArabic() ? `تم رفع الملف ${att.fileName}` : `Uploaded ${att.fileName}`,
          'success'
        );
      },
      error: (err) => {
        this.uploadingAttachment.set(false);
        input.value = '';
        this.toast.show(
          err?.error?.detail || (this.i18n.isArabic() ? 'فشل رفع الملف.' : 'Upload failed.'),
          'error'
        );
      }
    });
  }

  deleteAttachment(att: MedicalAttachment): void {
    const recordId = this.lastSavedRecordId();
    if (!recordId || this.deletingAttachmentId()) return;
    const msg = this.i18n.isArabic() ? `هل تريد حذف المرفق "${att.fileName}"؟` : `Delete attachment "${att.fileName}"?`;
    if (typeof window !== 'undefined' && !window.confirm(msg)) return;

    this.deletingAttachmentId.set(att.id);
    this.api.deleteRecordAttachment(recordId, att.id).subscribe({
      next: () => {
        this.deletingAttachmentId.set(null);
        this.uploadedAttachments.update((list) => list.filter((a) => a.id !== att.id));
        this.records.update((list) =>
          list.map((r) =>
            r.id === recordId ? { ...r, attachments: r.attachments.filter((a) => a.id !== att.id) } : r
          )
        );
        this.toast.show(this.i18n.isArabic() ? 'تم حذف المرفق.' : 'Attachment deleted.', 'success');
      },
      error: (err) => {
        this.deletingAttachmentId.set(null);
        this.toast.show(
          err?.error?.detail || (this.i18n.isArabic() ? 'فشل حذف المرفق.' : 'Delete failed.'),
          'error'
        );
      }
    });
  }

  isImageFile(att: MedicalAttachment): boolean {
    return att.contentType.startsWith('image/') || /\.(png|jpe?g|webp)$/i.test(att.fileName);
  }
}
