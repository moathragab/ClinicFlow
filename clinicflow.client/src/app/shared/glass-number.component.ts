import { ChangeDetectionStrategy, Component, EventEmitter, Input, Output, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { I18nService } from '../core/services/i18n.service';

@Component({
  selector: 'app-glass-number',
  standalone: true,
  imports: [FormsModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './glass-number.component.html',
  styleUrl: './glass-number.component.css'
})
export class GlassNumberComponent {
  readonly i18n = inject(I18nService);
  @Input() value: number | null = null;
  @Input() min: number | null = null;
  @Input() max: number | null = null;
  @Input() step = 1;
  @Input() placeholder = '';
  @Input() disabled = false;
  @Input() compact = false;
  @Output() valueChange = new EventEmitter<number | null>();

  onModelChange(raw: number | string | null): void {
    if (raw === '' || raw === null || raw === undefined) {
      this.value = null;
      this.valueChange.emit(null);
      return;
    }
    const parsed = Number(raw);
    if (Number.isNaN(parsed)) return;
    this.value = parsed;
    this.valueChange.emit(parsed);
  }

  onBlur(): void {
    if (this.value === null) return;
    let clamped = this.value;
    if (this.min !== null && clamped < this.min) clamped = this.min;
    if (this.max !== null && clamped > this.max) clamped = this.max;
    if (clamped !== this.value) {
      this.value = clamped;
      this.valueChange.emit(clamped);
    }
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
}
