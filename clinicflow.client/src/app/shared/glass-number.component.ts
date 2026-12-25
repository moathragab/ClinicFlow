import { ChangeDetectionStrategy, Component, EventEmitter, Input, OnChanges, Output, inject } from '@angular/core';
import { I18nService } from '../core/services/i18n.service';

@Component({
  selector: 'app-glass-number',
  standalone: true,
  imports: [],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './glass-number.component.html',
  styleUrl: './glass-number.component.css'
})
export class GlassNumberComponent implements OnChanges {
  readonly i18n = inject(I18nService);
  @Input() value: number | null = null;
  @Input() min: number | null = null;
  @Input() max: number | null = null;
  @Input() step = 1;
  @Input() placeholder = '';
  @Input() disabled = false;
  @Input() compact = false;
  @Output() valueChange = new EventEmitter<number | null>();

  displayValue = '';

  ngOnChanges(): void {
    const formatted = this.value === null || this.value === undefined || Number.isNaN(this.value)
      ? ''
      : this.i18n.toEnglishDigits(String(this.value));
    if (this.displayValue !== formatted) {
      const currentParsed = Number(this.displayValue);
      if (this.displayValue === '' || Number.isNaN(currentParsed) || currentParsed !== this.value) {
        this.displayValue = formatted;
      }
    }
  }

  onRawInput(event: Event): void {
    const input = event.target as HTMLInputElement;
    const cleaned = this.sanitizeNumericText(input.value);
    if (input.value !== cleaned) {
      input.value = cleaned;
    }
    this.displayValue = cleaned;
    this.onModelChange(cleaned);
  }

  onModelChange(raw: number | string | null): void {
    if (raw === '' || raw === null || raw === undefined) {
      this.value = null;
      this.displayValue = '';
      this.valueChange.emit(null);
      return;
    }
    const normalized = this.sanitizeNumericText(String(raw));
    if (normalized === '' || normalized === '-' || normalized === '.' || normalized === '-.') {
      return;
    }
    const parsed = Number(normalized);
    if (Number.isNaN(parsed)) return;
    this.value = parsed;
    this.valueChange.emit(parsed);
  }

  onBlur(): void {
    if (this.value === null || this.value === undefined || Number.isNaN(this.value)) {
      this.displayValue = '';
      return;
    }
    let clamped = this.value;
    if (this.min !== null && clamped < this.min) clamped = this.min;
    if (this.max !== null && clamped > this.max) clamped = this.max;
    if (clamped !== this.value) {
      this.value = clamped;
      this.valueChange.emit(clamped);
    }
    this.displayValue = this.i18n.toEnglishDigits(String(clamped));
  }

  adjust(direction: 1 | -1): void {
    if (this.disabled) return;
    const base = this.value ?? (this.min ?? 0);
    const stepStr = String(this.step);
    const decimals = stepStr.includes('.') ? stepStr.split('.')[1].length : 0;
    let next = Number((base + direction * this.step).toFixed(decimals));

    if (this.min !== null && next < this.min) next = this.min;
    if (this.max !== null && next > this.max) next = this.max;

    this.value = next;
    this.displayValue = this.i18n.toEnglishDigits(String(next));
    this.valueChange.emit(next);
  }

  onKeyDown(event: KeyboardEvent): void {
    if (event.key === 'ArrowUp') {
      event.preventDefault();
      this.adjust(1);
    } else if (event.key === 'ArrowDown') {
      event.preventDefault();
      this.adjust(-1);
    }
  }

  private sanitizeNumericText(raw: string): string {
    const ascii = this.i18n.toEnglishDigits(raw);
    const allowNegative = this.min === null || this.min < 0;
    const allowDecimal = !Number.isInteger(this.step);
    let out = '';
    let hasDot = false;

    for (let i = 0; i < ascii.length; i++) {
      const ch = ascii[i];
      if (ch >= '0' && ch <= '9') {
        out += ch;
      } else if (ch === '-' && allowNegative && out.length === 0) {
        out += ch;
      } else if (ch === '.' && allowDecimal && !hasDot) {
        hasDot = true;
        out += ch;
      }
    }
    return out;
  }
}
