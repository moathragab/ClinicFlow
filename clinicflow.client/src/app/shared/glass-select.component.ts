import { ChangeDetectionStrategy, Component, ElementRef, EventEmitter, HostListener, Input, OnChanges, Output, computed, inject, signal } from '@angular/core';
import { I18nService } from '../core/services/i18n.service';

export interface GlassSelectOption {
  value: string | null;
  label: string;
}

@Component({
  selector: 'app-glass-select',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './glass-select.component.html',
  styleUrl: './glass-select.component.css'
})
export class GlassSelectComponent implements OnChanges {
  private readonly host = inject(ElementRef<HTMLElement>);
  readonly i18n = inject(I18nService);

  @Input() options: GlassSelectOption[] = [];
  @Input() value: string | null = null;
  @Input() placeholder = '';
  @Output() valueChange = new EventEmitter<string | null>();

  readonly open = signal(false);
  private readonly optionsSig = signal<GlassSelectOption[]>([]);
  private readonly valueSig = signal<string | null>(null);
  private readonly placeholderSig = signal('');

  readonly selectedLabel = computed(() => {
    const val = this.valueSig();
    const match = this.optionsSig().find((o) => o.value === val);
    return match ? match.label : (this.placeholderSig() || this.i18n.t('selectPlaceholder'));
  });

  ngOnChanges(): void {
    this.optionsSig.set(this.options);
    this.valueSig.set(this.value);
    this.placeholderSig.set(this.placeholder);
  }

  toggle(event: Event): void {
    event.stopPropagation();
    this.open.update((v) => !v);
  }

  pick(val: string | null, event: Event): void {
    event.stopPropagation();
    this.value = val;
    this.valueSig.set(val);
    this.valueChange.emit(val);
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
}
