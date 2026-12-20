import { ChangeDetectionStrategy, Component, ElementRef, EventEmitter, HostListener, Input, OnChanges, Output, computed, inject, signal } from '@angular/core';
import { I18nService } from '../core/services/i18n.service';

interface CalendarDay {
  iso: string;
  day: number;
  inMonth: boolean;
  disabled: boolean;
  isToday: boolean;
}

const MONTHS_EN = [
  'January', 'February', 'March', 'April', 'May', 'June',
  'July', 'August', 'September', 'October', 'November', 'December'
];
const MONTHS_AR = [
  'يناير', 'فبراير', 'مارس', 'أبريل', 'مايو', 'يونيو',
  'يوليو', 'أغسطس', 'سبتمبر', 'أكتوبر', 'نوفمبر', 'ديسمبر'
];
const WEEKDAYS_EN = ['Su', 'Mo', 'Tu', 'We', 'Th', 'Fr', 'Sa'];
const WEEKDAYS_AR = ['أح', 'إث', 'ثل', 'أر', 'خم', 'جم', 'سب'];

@Component({
  selector: 'app-glass-date-picker',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './glass-date-picker.component.html',
  styleUrl: './glass-date-picker.component.css'
})
export class GlassDatePickerComponent implements OnChanges {
  readonly i18n = inject(I18nService);
  private readonly host = inject(ElementRef<HTMLElement>);

  @Input() value = '';
  @Input() min = '';
  @Output() valueChange = new EventEmitter<string>();

  readonly open = signal(false);
  readonly viewYear = signal(new Date().getFullYear());
  readonly viewMonth = signal(new Date().getMonth());
  private readonly valueSig = signal('');
  private readonly minSig = signal('');

  readonly monthTitle = computed(() => {
    const names = this.i18n.isArabic() ? MONTHS_AR : MONTHS_EN;
    return `${names[this.viewMonth()]} ${this.viewYear()}`;
  });

  readonly weekdays = computed(() => (this.i18n.isArabic() ? WEEKDAYS_AR : WEEKDAYS_EN));

  readonly formattedValue = computed(() => {
    const val = this.valueSig();
    const d = this.parseIso(val);
    if (!d) return val || '--';
    const months = this.i18n.isArabic() ? MONTHS_AR : MONTHS_EN;
    const days = this.i18n.isArabic()
      ? ['الأحد', 'الاثنين', 'الثلاثاء', 'الأربعاء', 'الخميس', 'الجمعة', 'السبت']
      : ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'];
    return `${days[d.getDay()]} · ${d.getDate()} ${months[d.getMonth()]} ${d.getFullYear()}`;
  });

  readonly daysGrid = computed<CalendarDay[]>(() => {
    const y = this.viewYear();
    const m = this.viewMonth();
    const min = this.minSig();
    const first = new Date(y, m, 1);
    const startOffset = first.getDay();
    const start = new Date(y, m, 1 - startOffset);
    const todayIso = this.toIso(new Date());

    const cells: CalendarDay[] = [];
    for (let i = 0; i < 42; i++) {
      const d = new Date(start.getFullYear(), start.getMonth(), start.getDate() + i);
      const iso = this.toIso(d);
      cells.push({
        iso,
        day: d.getDate(),
        inMonth: d.getMonth() === m,
        disabled: Boolean(min && iso < min),
        isToday: iso === todayIso
      });
    }
    return cells;
  });

  ngOnChanges(): void {
    this.valueSig.set(this.value);
    this.minSig.set(this.min);
    const parsed = this.parseIso(this.value);
    if (parsed) {
      this.viewYear.set(parsed.getFullYear());
      this.viewMonth.set(parsed.getMonth());
    }
  }

  toggle(event: Event): void {
    event.stopPropagation();
    const next = !this.open();
    if (next) {
      const parsed = this.parseIso(this.value);
      if (parsed) {
        this.viewYear.set(parsed.getFullYear());
        this.viewMonth.set(parsed.getMonth());
      }
    }
    this.open.set(next);
  }

  shiftMonth(delta: number, event: Event): void {
    event.stopPropagation();
    let m = this.viewMonth() + delta;
    let y = this.viewYear();
    if (m < 0) {
      m = 11;
      y -= 1;
    } else if (m > 11) {
      m = 0;
      y += 1;
    }
    this.viewMonth.set(m);
    this.viewYear.set(y);
  }

  pickDay(cell: CalendarDay, event: Event): void {
    event.stopPropagation();
    if (cell.disabled) return;
    this.value = cell.iso;
    this.valueSig.set(cell.iso);
    this.valueChange.emit(cell.iso);
    this.open.set(false);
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

  private parseIso(iso: string): Date | null {
    const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(iso || '');
    if (!match) return null;
    return new Date(Number(match[1]), Number(match[2]) - 1, Number(match[3]));
  }

  private toIso(d: Date): string {
    const y = d.getFullYear();
    const m = String(d.getMonth() + 1).padStart(2, '0');
    const day = String(d.getDate()).padStart(2, '0');
    return `${y}-${m}-${day}`;
  }
}
