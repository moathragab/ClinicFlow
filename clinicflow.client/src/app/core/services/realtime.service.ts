import { Injectable, NgZone, OnDestroy, effect, inject, signal } from '@angular/core';
import { HubConnection, HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import { Observable, Subject } from 'rxjs';
import { resolveApiUrl } from '../api-config';
import { AuthService } from './auth.service';
import { ClinicApiService } from './clinic-api.service';

export interface AppointmentRealtimeEvent {
  appointmentId: string;
  doctorId: string;
  code: string;
  status: string;
  occurredAtUtc?: string;
}

export interface MedicalRecordRealtimeEvent {
  recordId: string;
  doctorId: string;
  action: string;
  occurredAtUtc?: string;
}

export interface NotificationRealtimeEvent {
  eventType: string;
  occurredAtUtc?: string;
}

export interface DirectoryRealtimeEvent {
  doctorId?: string | null;
  occurredAtUtc?: string;
}

@Injectable({ providedIn: 'root' })
export class RealtimeService implements OnDestroy {
  private readonly auth = inject(AuthService);
  private readonly api = inject(ClinicApiService);
  private readonly ngZone = inject(NgZone);

  private hub: HubConnection | null = null;
  private activeUserKey: string | null = null;
  private connectionGeneration = 0;

  readonly connected = signal(false);

  private readonly pulseSubject = new Subject<DirectoryRealtimeEvent>();
  private readonly appointmentSubject = new Subject<AppointmentRealtimeEvent>();
  private readonly recordSubject = new Subject<MedicalRecordRealtimeEvent>();
  private readonly notificationSubject = new Subject<NotificationRealtimeEvent>();
  private readonly directorySubject = new Subject<DirectoryRealtimeEvent>();

  readonly pulseChanged$: Observable<DirectoryRealtimeEvent> = this.pulseSubject.asObservable();
  readonly appointmentsChanged$: Observable<AppointmentRealtimeEvent> = this.appointmentSubject.asObservable();
  readonly recordsChanged$: Observable<MedicalRecordRealtimeEvent> = this.recordSubject.asObservable();
  readonly notificationsChanged$: Observable<NotificationRealtimeEvent> = this.notificationSubject.asObservable();
  readonly directoryChanged$: Observable<DirectoryRealtimeEvent> = this.directorySubject.asObservable();

  constructor() {
    effect(() => {
      if (!this.auth.initialized()) return;
      const userKey = this.auth.user()?.id ?? 'anon';
      if (this.activeUserKey === userKey && this.hub) return;
      this.activeUserKey = userKey;
      void this.reconnect();
    });
  }

  ngOnDestroy(): void {
    this.connectionGeneration++;
    const current = this.hub;
    this.hub = null;
    if (current) {
      void current.stop().catch(() => {});
    }
    this.pulseSubject.complete();
    this.appointmentSubject.complete();
    this.recordSubject.complete();
    this.notificationSubject.complete();
    this.directorySubject.complete();
  }

  private async reconnect(): Promise<void> {
    if (
      typeof window === 'undefined' ||
      typeof WebSocket === 'undefined' ||
      (typeof navigator !== 'undefined' && navigator.userAgent?.includes('jsdom'))
    ) {
      return;
    }

    const gen = ++this.connectionGeneration;
    const prev = this.hub;
    this.hub = null;
    this.connected.set(false);
    if (prev && prev.state !== HubConnectionState.Disconnected) {
      try {
        await prev.stop();
      } catch {
        // Ignore stop errors during reconnect
      }
    }
    if (gen !== this.connectionGeneration) return;

    const conn = new HubConnectionBuilder()
      .withUrl(resolveApiUrl('/hubs/clinic'), { withCredentials: true })
      .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
      .configureLogging(LogLevel.Warning)
      .build();

    conn.onreconnecting(() => {
      this.ngZone.run(() => this.connected.set(false));
    });
    conn.onreconnected(() => {
      this.ngZone.run(() => {
        this.connected.set(true);
        this.api.clearCache();
        this.pulseSubject.next({});
        this.directorySubject.next({});
      });
    });
    conn.onclose(() => {
      if (this.hub === conn) {
        this.ngZone.run(() => this.connected.set(false));
      }
    });

    conn.on('ClinicPulseChanged', (payload: DirectoryRealtimeEvent) => {
      this.ngZone.run(() => {
        this.api.clearCache('pulse');
        this.api.clearCache('slots:');
        this.pulseSubject.next(payload ?? {});
      });
    });

    conn.on('AppointmentUpdated', (payload: AppointmentRealtimeEvent) => {
      this.ngZone.run(() => {
        this.api.clearCache('my:');
        this.api.clearCache('doctor:');
        this.api.clearCache('admin:');
        this.api.clearCache('slots:');
        this.api.clearCache('pulse');
        this.appointmentSubject.next(payload);
      });
    });

    conn.on('MedicalRecordUpdated', (payload: MedicalRecordRealtimeEvent) => {
      this.ngZone.run(() => {
        this.api.clearCache('my:records');
        this.api.clearCache('doctor:records');
        this.recordSubject.next(payload);
      });
    });

    conn.on('NotificationReceived', (payload: NotificationRealtimeEvent) => {
      this.ngZone.run(() => {
        this.api.clearCache('my:notifications');
        this.notificationSubject.next(payload);
      });
    });

    conn.on('DirectoryChanged', (payload: DirectoryRealtimeEvent) => {
      this.ngZone.run(() => {
        this.api.clearCache('doctors:');
        this.api.clearCache('specialties');
        this.api.clearCache('schedule:');
        this.api.clearCache('slots:');
        this.api.clearCache('pulse');
        this.api.clearCache('admin:');
        this.directorySubject.next(payload ?? {});
      });
    });

    this.hub = conn;
    try {
      await conn.start();
      if (gen === this.connectionGeneration && this.hub === conn) {
        this.ngZone.run(() => this.connected.set(true));
      }
    } catch {
      if (gen === this.connectionGeneration && this.hub === conn) {
        this.ngZone.run(() => this.connected.set(false));
      }
    }
  }
}
