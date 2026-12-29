import { Component, computed, input } from '@angular/core';

export interface Bar {
  label: string;
  value: number;
}

/** Horizontal bars for one series: one hue, value written at the end of each bar. */
@Component({
  selector: 'app-bar-list',
  template: `
    <ul class="bars">
      @for (bar of bars(); track bar.label) {
        <li [title]="bar.label + ' : ' + bar.value">
          <span class="bar-label">{{ bar.label }}</span>
          <span class="bar-track"><span class="bar" [style.width.%]="width(bar)"></span></span>
          <span class="bar-value">{{ bar.value }}</span>
        </li>
      }
    </ul>
  `,
})
export class BarList {
  readonly bars = input.required<Bar[]>();
  private readonly max = computed(() => Math.max(1, ...this.bars().map((b) => b.value)));

  width(bar: Bar): number {
    return (100 * bar.value) / this.max();
  }
}
