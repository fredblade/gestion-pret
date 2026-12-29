import { Component, computed, input } from '@angular/core';
import { MonthActivity } from '../core/models';

const HEIGHT = 180;
const STEP = 48;

interface Column {
  month: string;
  x: number;
  approved: number;
  refused: number;
  approvedHeight: number;
  refusedHeight: number;
}

/** Decisions per month, approvals and refusals stacked on one axis. */
@Component({
  selector: 'app-decision-chart',
  template: `
    <div class="legend">
      <span><i class="swatch approved"></i> Approuvées</span>
      <span><i class="swatch refused"></i> Refusées</span>
    </div>
    <svg
      [attr.viewBox]="'0 0 ' + width() + ' ' + (height + 36)"
      role="img"
      aria-label="Nombre de demandes approuvées et refusées par mois"
    >
      <line
        x1="0"
        [attr.x2]="width()"
        [attr.y1]="height + 14"
        [attr.y2]="height + 14"
        class="axis"
      />
      @for (column of columns(); track column.month) {
        <g>
          <title>
            {{ column.month }} : {{ column.approved }} approuvées, {{ column.refused }} refusées
          </title>
          <rect
            class="approved"
            [attr.x]="column.x"
            width="24"
            rx="3"
            [attr.y]="height + 14 - column.approvedHeight"
            [attr.height]="column.approvedHeight"
          />
          <rect
            class="refused"
            [attr.x]="column.x"
            width="24"
            rx="3"
            [attr.y]="height + 12 - column.approvedHeight - column.refusedHeight"
            [attr.height]="column.refusedHeight"
          />
          <text
            [attr.x]="column.x + 12"
            [attr.y]="height + 8 - column.approvedHeight - column.refusedHeight"
          >
            {{ column.approved + column.refused }}
          </text>
          <text [attr.x]="column.x + 12" [attr.y]="height + 30">
            {{ column.month.slice(5) }}/{{ column.month.slice(2, 4) }}
          </text>
        </g>
      }
    </svg>
  `,
})
export class DecisionChart {
  readonly months = input.required<MonthActivity[]>();
  protected readonly height = HEIGHT;
  protected readonly width = computed(() => this.months().length * STEP);

  readonly columns = computed<Column[]>(() => {
    const max = Math.max(1, ...this.months().map((m) => m.approved + m.refused));
    return this.months().map((m, i) => ({
      month: m.month,
      x: i * STEP + 12,
      approved: m.approved,
      refused: m.refused,
      approvedHeight: (m.approved / max) * HEIGHT,
      refusedHeight: (m.refused / max) * HEIGHT,
    }));
  });
}
