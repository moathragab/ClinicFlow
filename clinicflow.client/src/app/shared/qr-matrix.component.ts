import { ChangeDetectionStrategy, Component, Input, OnChanges } from '@angular/core';

@Component({
  selector: 'app-qr-matrix',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './qr-matrix.component.html',
  styleUrl: './qr-matrix.component.css'
})
export class QrMatrixComponent implements OnChanges {
  @Input() value = 'CF-0000';
  @Input() size = 84;
  cells: { x: number; y: number }[] = [];

  ngOnChanges(): void {
    this.cells = this.buildMatrix(this.value || 'CF-0000');
  }

  private buildMatrix(seedText: string): { x: number; y: number }[] {
    const out: { x: number; y: number }[] = [];
    const drawFinder = (ox: number, oy: number) => {
      for (let y = 0; y < 7; y++) {
        for (let x = 0; x < 7; x++) {
          const border = x === 0 || x === 6 || y === 0 || y === 6;
          const inner = x >= 2 && x <= 4 && y >= 2 && y <= 4;
          if (border || inner) out.push({ x: ox + x, y: oy + y });
        }
      }
    };
    drawFinder(0, 0);
    drawFinder(14, 0);
    drawFinder(0, 14);

    let hash = 2166136261;
    for (let i = 0; i < seedText.length; i++) {
      hash ^= seedText.charCodeAt(i);
      hash = Math.imul(hash, 16777619);
    }

    for (let y = 0; y < 21; y++) {
      for (let x = 0; x < 21; x++) {
        const inFinder = (x < 8 && y < 8) || (x >= 13 && y < 8) || (x < 8 && y >= 13);
        if (inFinder) continue;
        hash = Math.imul(hash ^ (x * 31 + y * 17), 16777619);
        if ((hash >>> 0) % 2 === 0) out.push({ x, y });
      }
    }
    return out;
  }
}
