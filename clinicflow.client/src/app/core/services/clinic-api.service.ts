import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, concat, finalize, of, shareReplay, tap } from 'rxjs';
import {
  AdminAnalytics,
  Appointment,
  ClinicPulse,
  Doctor,
  DoctorScheduleDay,
  HealthStatus,
  MedicalAttachment,
  MedicalRecord,
  NotificationItem,
  PrescriptionInput,
  Specialty,
  TimeSlot
} from '../models/api.models';

interface CacheEntry<T> {
  ts: number;
  data: T;
}

@Injectable({ providedIn: 'root' })
export class ClinicApiService {
  private readonly http = inject(HttpClient);
  private readonly cache = new Map<string, CacheEntry<unknown>>();
  private readonly inFlight = new Map<string, Observable<unknown>>();

  clearCache(prefix?: string): void {
    if (!prefix) {
      this.cache.clear();
      this.inFlight.clear();
      return;
    }
    for (const key of this.cache.keys()) {
      if (key.startsWith(prefix)) this.cache.delete(key);
    }
    for (const key of this.inFlight.keys()) {
      if (key.startsWith(prefix)) this.inFlight.delete(key);
    }
  }

  getHealth(): Observable<HealthStatus> {
    return this.cachedSwr('health', () => this.http.get<HealthStatus>('/api/health'), 15_000);
  }

  getSpecialties(): Observable<Specialty[]> {
    return this.cachedSwr('specialties', () => this.http.get<Specialty[]>('/api/directory/specialties'), 60_000);
  }

  getClinicPulse(): Observable<ClinicPulse> {
    return this.cachedSwr('pulse', () => this.http.get<ClinicPulse>('/api/directory/pulse'), 15_000);
  }

  getDoctors(specialtyId?: string | null, search?: string, includeInactive = false): Observable<Doctor[]> {
    let params = new HttpParams();
    if (specialtyId) params = params.set('specialtyId', specialtyId);
    if (search && search.trim()) params = params.set('search', search.trim());
    if (includeInactive) params = params.set('includeInactive', 'true');
    const key = `doctors:${specialtyId ?? ''}:${search?.trim() ?? ''}:${includeInactive}`;
    return this.cachedSwr(key, () => this.http.get<Doctor[]>('/api/directory/doctors', { params }), 30_000);
  }

  getDoctorSchedule(doctorId: string): Observable<DoctorScheduleDay[]> {
    return this.cachedSwr(
      `schedule:${doctorId}`,
      () => this.http.get<DoctorScheduleDay[]>(`/api/directory/doctors/${doctorId}/schedule`),
      30_000
    );
  }

  updateDoctorSchedule(doctorId: string, days: DoctorScheduleDay[]): Observable<DoctorScheduleDay[]> {
    return this.http.put<DoctorScheduleDay[]>(`/api/directory/doctors/${doctorId}/schedule`, { days }).pipe(
      tap((updated) => {
        this.cache.set(`schedule:${doctorId}`, { ts: Date.now(), data: updated });
        this.clearCache('slots:');
        this.clearCache('pulse');
      })
    );
  }

  createSpecialty(name: string, nameAr: string, slug: string): Observable<Specialty> {
    return this.http.post<Specialty>('/api/directory/specialties', { name, nameAr, slug }).pipe(
      tap(() => {
        this.clearCache('specialties');
        this.clearCache('admin:');
        this.clearCache('pulse');
      })
    );
  }

  createDoctor(payload: {
    email: string;
    fullName: string;
    fullNameAr: string;
    password: string;
    specialtyId: string;
    bio: string;
    bioAr?: string;
    roomNumber: string;
    consultationFee: number;
    yearsExperience: number;
  }): Observable<Doctor> {
    return this.http.post<Doctor>('/api/directory/doctors', payload).pipe(
      tap(() => {
        this.clearCache('doctors:');
        this.clearCache('specialties');
        this.clearCache('admin:');
        this.clearCache('pulse');
      })
    );
  }

  toggleDoctorActive(doctorId: string): Observable<{ id: string; isActive: boolean }> {
    return this.http.patch<{ id: string; isActive: boolean }>(`/api/directory/doctors/${doctorId}/active`, {}).pipe(
      tap(() => {
        this.clearCache('doctors:');
        this.clearCache('specialties');
        this.clearCache('admin:');
        this.clearCache('slots:');
        this.clearCache('pulse');
      })
    );
  }

  uploadDoctorAvatar(doctorId: string, file: File): Observable<{ avatarUrl: string; storageProvider: string }> {
    const form = new FormData();
    form.append('file', file);
    return this.http
      .post<{ avatarUrl: string; storageProvider: string }>(`/api/directory/doctors/${doctorId}/avatar`, form)
      .pipe(tap(() => this.clearCache('doctors:')));
  }

  deleteDoctorAvatar(doctorId: string): Observable<{ id: string; avatarUrl: string | null }> {
    return this.http
      .delete<{ id: string; avatarUrl: string | null }>(`/api/directory/doctors/${doctorId}/avatar`)
      .pipe(tap(() => this.clearCache('doctors:')));
  }

  getSlots(doctorId: string, date: string): Observable<TimeSlot[]> {
    const params = new HttpParams().set('doctorId', doctorId).set('date', date);
    return this.cachedSwr(
      `slots:${doctorId}:${date}`,
      () => this.http.get<TimeSlot[]>('/api/appointments/slots', { params }),
      10_000
    );
  }

  bookAppointment(doctorId: string, startAtUtc: string, reason?: string): Observable<Appointment> {
    return this.http
      .post<Appointment>('/api/appointments/', {
        doctorId,
        startAtUtc,
        reason: reason?.trim() || null
      })
      .pipe(
        tap(() => {
          this.clearCache('slots:');
          this.clearCache('pulse');
          this.clearCache('my:');
          this.clearCache('admin:');
          this.clearCache('doctor:');
        })
      );
  }

  getMyAppointments(): Observable<Appointment[]> {
    return this.cachedSwr('my:appointments', () => this.http.get<Appointment[]>('/api/appointments/my'), 20_000);
  }

  getDoctorPortalDoctors(): Observable<Doctor[]> {
    return this.http.get<Doctor[]>('/api/directory/doctor-portal');
  }

  getSelectedPortalDoctorId(): string | null {
    try {
      return sessionStorage.getItem('cf_doctor_portal_id');
    } catch {
      return null;
    }
  }

  setSelectedPortalDoctorId(doctorId: string | null): void {
    try {
      if (doctorId) {
        sessionStorage.setItem('cf_doctor_portal_id', doctorId);
      } else {
        sessionStorage.removeItem('cf_doctor_portal_id');
      }
    } catch {
      // Ignore storage errors
    }
  }

  getDoctorQueue(doctorId?: string | null): Observable<Appointment[]> {
    let params = new HttpParams();
    if (doctorId) params = params.set('doctorId', doctorId);
    const key = `doctor:queue:${doctorId ?? 'self'}`;
    return this.cachedSwr(key, () => this.http.get<Appointment[]>('/api/appointments/doctor-queue', { params }), 15_000);
  }

  getAllAppointments(search?: string, status?: string): Observable<Appointment[]> {
    let params = new HttpParams();
    if (search && search.trim()) params = params.set('search', search.trim());
    if (status && status.trim()) params = params.set('status', status.trim());
    const key = `admin:appts:${search?.trim() ?? ''}:${status?.trim() ?? ''}`;
    return this.cachedSwr(key, () => this.http.get<Appointment[]>('/api/appointments/admin', { params }), 15_000);
  }

  updateAppointmentStatus(id: string, status: string): Observable<{ id: string; code: string; status: string }> {
    return this.http.patch<{ id: string; code: string; status: string }>(`/api/appointments/${id}/status`, { status }).pipe(
      tap(() => {
        this.clearCache('my:');
        this.clearCache('doctor:');
        this.clearCache('admin:');
        this.clearCache('slots:');
        this.clearCache('pulse');
      })
    );
  }

  checkInByCode(code: string): Observable<{ id: string; code: string; status: string }> {
    const trimmed = code.trim();
    const raw = trimmed.startsWith('#') ? trimmed.slice(1) : trimmed;
    const clean = encodeURIComponent(raw);
    return this.http.post<{ id: string; code: string; status: string }>(`/api/appointments/check-in/${clean}`, {}).pipe(
      tap(() => {
        this.clearCache('admin:');
        this.clearCache('doctor:');
        this.clearCache('my:');
        this.clearCache('pulse');
      })
    );
  }

  getMyRecords(): Observable<MedicalRecord[]> {
    return this.cachedSwr('my:records', () => this.http.get<MedicalRecord[]>('/api/records/my'), 25_000);
  }

  getDoctorRecords(doctorId?: string | null): Observable<MedicalRecord[]> {
    let params = new HttpParams();
    if (doctorId) params = params.set('doctorId', doctorId);
    const key = `doctor:records:${doctorId ?? 'self'}`;
    return this.cachedSwr(key, () => this.http.get<MedicalRecord[]>('/api/records/doctor-portal', { params }), 15_000);
  }

  getRecordByAppointment(appointmentId: string): Observable<MedicalRecord | null> {
    return this.http.get<MedicalRecord | null>(`/api/records/by-appointment/${appointmentId}`);
  }

  upsertMedicalRecord(payload: {
    appointmentId: string;
    diagnosis: string;
    clinicalNotes: string | null;
    bloodPressure: string | null;
    heartRateBpm: number | null;
    temperatureC: number | null;
    prescriptions: PrescriptionInput[];
  }): Observable<MedicalRecord> {
    return this.http.post<MedicalRecord>('/api/records/', payload).pipe(
      tap(() => {
        this.clearCache('my:');
        this.clearCache('doctor:');
        this.clearCache('admin:');
      })
    );
  }

  uploadRecordAttachment(recordId: string, file: File): Observable<MedicalAttachment> {
    const form = new FormData();
    form.append('file', file);
    return this.http
      .post<MedicalAttachment>(`/api/records/${recordId}/attachments`, form)
      .pipe(
        tap(() => {
          this.clearCache('my:');
          this.clearCache('doctor:');
        })
      );
  }

  deleteRecordAttachment(recordId: string, attachmentId: string): Observable<{ id: string; recordId: string }> {
    return this.http
      .delete<{ id: string; recordId: string }>(`/api/records/${recordId}/attachments/${attachmentId}`)
      .pipe(
        tap(() => {
          this.clearCache('my:');
          this.clearCache('doctor:');
        })
      );
  }

  getMyNotifications(): Observable<NotificationItem[]> {
    return this.cachedSwr('my:notifications', () => this.http.get<NotificationItem[]>('/api/notifications/my'), 15_000);
  }

  markNotificationRead(id: string): Observable<void> {
    return this.http
      .patch<void>(`/api/notifications/${id}/read`, {})
      .pipe(tap(() => this.clearCache('my:notifications')));
  }

  markAllNotificationsRead(): Observable<void> {
    return this.http
      .post<void>('/api/notifications/read-all', {})
      .pipe(tap(() => this.clearCache('my:notifications')));
  }

  getAdminAnalytics(): Observable<AdminAnalytics> {
    return this.cachedSwr('admin:analytics', () => this.http.get<AdminAnalytics>('/api/admin/analytics'), 15_000);
  }

  private cachedSwr<T>(key: string, factory: () => Observable<T>, ttlMs: number): Observable<T> {
    const entry = this.cache.get(key) as CacheEntry<T> | undefined;
    const isFresh = entry !== undefined && Date.now() - entry.ts < ttlMs;
    if (isFresh) {
      return of(entry.data);
    }

    let req$ = this.inFlight.get(key) as Observable<T> | undefined;
    if (!req$) {
      req$ = factory().pipe(
        tap((data) => {
          this.cache.set(key, { ts: Date.now(), data });
        }),
        finalize(() => {
          this.inFlight.delete(key);
        }),
        shareReplay(1)
      );
      this.inFlight.set(key, req$);
    }

    return entry ? concat(of(entry.data), req$) : req$;
  }
}
