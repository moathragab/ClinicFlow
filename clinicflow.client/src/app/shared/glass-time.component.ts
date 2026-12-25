import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  EventEmitter,
  HostListener,
  Input,
  OnChanges,
  Output,
  computed,
  inject,
  signal
} from '@angular/core';
import { I18nService } from '../core/services/i18n.service';

export interface GlassTimeOption {
  value: string;
  label12En: string;
}

function buildTimeOptions(): GlassTimeOption[] {
  const list: GlassTimeOption[] = [];
  for (let h = 0; h < 24; h++) {
    for (let m = 0; m < 60; m += 15) {
      const hh = String(h).padStart(2, '0');
      const mm = String(m).padStart(2, '0');
      const value = `${hh}:${mm}`;
      const period = h >= 12 ? 'PM' : 'AM';
      const h12 = h % 12 === 0 ? 12 : h % 12;
      const label12En = `${String(h12).padStart(2, '0')}:${mm} ${period}`;
      list.push({ value, label12En });
    }
  }
  return list;
}

const TIME_OPTIONS = buildTimeOptions();

@Component({
  selector: 'app-glass-time',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './glass-time.component.html',
  styleUrl: './glass-time.component.css'
})
export class GlassTimeComponent implements OnChanges {
  readonly i18n = inject(I18nService);
  private readonly host = inject(ElementRef<HTMLElement>);

  @Input() value = '09:00';
  @Input() disabled = false;
  @Input() ariaLabel = '';
  @Output() valueChange = new EventEmitter<string>();

  readonly open = signal(false);
  readonly hourText = signal('09');
  readonly minuteText = signal('00');
  private readonly valueSig = signal('09:00');
  readonly options = TIME_OPTIONS;

  readonly normalizedValue = computed(() => this.normalizeHm(this.valueSig()));

  readonly displayLabel = computed(() => this.formatDisplay(this.normalizedValue()));

  ngOnChanges(): void {
    const norm = this.normalizeHm(this.value);
    this.valueSig.set(norm);
    const [hh, mm] = norm.split(':');
    this.hourText.set(hh);
    this.minuteText.set(mm);
    if (this.disabled && this.open()) {
      this.open.set(false);
    }
  }

  toggle(event: Event): void {
    event.stopPropagation();
    if (this.disabled) return;
    const next = !this.open();
    this.open.set(next);
    if (next) {
      setTimeout(() => this.scrollSelectedIntoView(), 0);
    }
  }

  pick(val: string, event: Event): void {
    event.stopPropagation();
    if (this.disabled) return;
    this.commitValue(val);
    this.open.set(false);
  }

  formatOptionLabel(opt: GlassTimeOption): string {
    return this.i18n.formatSlot(opt.label12En);
  }

  onHourInput(event: Event): void {
    const input = event.target as HTMLInputElement;
    const digits = this.i18n.toEnglishDigits(input.value).replace(/\D/g, '').slice(0, 2);
    if (input.value !== digits) input.value = digits;
    this.hourText.set(digits);
    this.tryEmitTyped();
  }

  onMinuteInput(event: Event): void {
    const input = event.target as HTMLInputElement;
    const digits = this.i18n.toEnglishDigits(input.value).replace(/\D/g, '').slice(0, 2);
    if (input.value !== digits) input.value = digits;
    this.minuteText.set(digits);
    this.tryEmitTyped();
  }

  onManualBlur(): void {
    const rawH = Number.parseInt(this.hourText() || '0', 10);
    const rawM = Number.parseInt(this.minuteText() || '0', 10);
    const h = Number.isNaN(rawH) ? 0 : Math.min(23, Math.max(0, rawH));
    const m = Number.isNaN(rawM) ? 0 : Math.min(59, Math.max(0, rawM));
    const formatted = `${String(h).padStart(2, '0')}:${String(m).padStart(2, '0')}`;
    this.commitValue(formatted);
  }

  @HostListener('document:click', ['$event'])
  onDocClick(event: Event): void {
    if (!this.open()) return;
    if (!this.host.nativeElement.contains(event.target as Node)) {
      this.open.set(false);
    }
  }

  @HostListener('document:keydown.escape')
  onEscape(): void {
    if (this.open()) this.open.set(false);
  }

  private tryEmitTyped(): void {
    const hs = this.hourText();
    const ms = this.minuteText();
    if (hs.length === 0 || ms.length === 0) return;
    const h = Number.parseInt(hs, 10);
    const m = Number.parseInt(ms, 10);
    if (Number.isNaN(h) || Number.isNaN(m) || h < 0 || h > 23 || m < 0 || m > 59) return;
    const formatted = `${String(h).padStart(2, '0')}:${String(m).padStart(2, '0')}`;
    this.value = formatted;
    this.valueSig.set(formatted);
    this.valueChange.emit(formatted);
  }

  private commitValue(val: string): void {
    const norm = this.normalizeHm(val);
    this.value = norm;
    this.valueSig.set(norm);
    const [hh, mm] = norm.split(':');
    this.hourText.set(hh);
    this.minuteText.set(mm);
    this.valueChange.emit(norm);
  }

  private normalizeHm(raw: string | null | undefined): string {
    const clean = this.i18n.toEnglishDigits(raw ?? '').trim();
    const match = /^(\d{1,2}):(\d{1,2})/.exec(clean);
    if (!match) return '09:00';
    const h = Math.min(23, Math.max(0, Number.parseInt(match[1], 10)));
    const m = Math.min(59, Math.max(0, Number.parseInt(match[2], 10)));
    return `${String(h).padStart(2, '0')}:${String(m).padStart(2, '0')}`;
  }

  private formatDisplay(hm: string): string {
    const [hh, mm] = hm.split(':');
    const h = Number.parseInt(hh, 10);
    const period = h >= 12 ? 'PM' : 'AM';
    const h12 = h % 12 === 0 ? 12 : h % 12;
    return this.i18n.formatSlot(`${String(h12).padStart(2, '0')}:${mm} ${period}`);
  }

  private scrollSelectedIntoView(): void {
    const el = this.host.nativeElement.querySelector('.gt-option.active');
    if (el && typeof el.scrollIntoView === 'function') {
      el.scrollIntoView({ block: 'nearest' });
    }
  }
}
