import { CommonModule } from '@angular/common';
import { Component, DestroyRef, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { resolveAssetUrl } from '../../core/api-config';
import { Doctor, Specialty } from '../../core/models/api.models';
import { ClinicApiService } from '../../core/services/clinic-api.service';
import { AuthService } from '../../core/services/auth.service';
import { I18nService } from '../../core/services/i18n.service';
import { RealtimeService } from '../../core/services/realtime.service';
import { GlassSelectComponent, GlassSelectOption } from '../../shared/glass-select.component';

@Component({
  selector: 'app-doctors-directory',
  standalone: true,
  imports: [CommonModule, FormsModule, GlassSelectComponent],
  templateUrl: './doctors-directory.component.html',
  styleUrl: './doctors-directory.component.css'
})
export class DoctorsDirectoryComponent implements OnInit, OnDestroy {
  readonly assetUrl = resolveAssetUrl;
  readonly i18n = inject(I18nService);
  readonly auth = inject(AuthService);
  private readonly api = inject(ClinicApiService);
  private readonly realtime = inject(RealtimeService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly router = inject(Router);

  readonly specialties = signal<Specialty[]>([]);
  readonly doctors = signal<Doctor[]>([]);
  readonly loading = signal(true);
  readonly specialtyId = signal<string | null>(null);
  readonly search = signal('');

  private searchTimer: ReturnType<typeof setTimeout> | null = null;

  readonly specialtyOptions = computed<GlassSelectOption[]>(() => [
    { value: null, label: this.i18n.t('allSpecialties') },
    ...this.specialties().map((sp) => ({
      value: sp.id,
      label: this.i18n.isArabic() ? sp.nameAr : sp.name
    }))
  ]);

  ngOnInit(): void {
    this.api.getSpecialties().subscribe({ next: (s) => this.specialties.set(s), error: () => {} });
    this.load();

    this.realtime.directoryChanged$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        this.api.getSpecialties().subscribe({ next: (s) => this.specialties.set(s), error: () => {} });
        this.load();
      });
  }

  ngOnDestroy(): void {
    if (this.searchTimer) clearTimeout(this.searchTimer);
  }

  onSearchChange(term: string): void {
    this.search.set(term);
    if (this.searchTimer) clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => this.load(), 220);
  }

  load(): void {
    if (this.doctors().length === 0) this.loading.set(true);
    this.api.getDoctors(this.specialtyId(), this.search()).subscribe({
      next: (list) => {
        this.doctors.set(list);
        this.loading.set(false);
      },
      error: () => this.loading.set(false)
    });
  }

  book(doc: Doctor): void {
    this.router.navigate(['/'], {
      queryParams: { doctorId: doc.id, specialtyId: doc.specialtyId },
      fragment: 'booking-panel'
    });
  }
}
