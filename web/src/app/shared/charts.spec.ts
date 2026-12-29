import { TestBed } from '@angular/core/testing';
import { BarList } from './bar-list';
import { DecisionChart } from './decision-chart';

describe('charts', () => {
  it('scales bars to the largest value', () => {
    const fixture = TestBed.createComponent(BarList);
    fixture.componentRef.setInput('bars', [
      { label: 'a', value: 5 },
      { label: 'b', value: 20 },
    ]);

    expect(fixture.componentInstance.width({ label: 'a', value: 5 })).toBe(25);
  });

  it('stacks approvals and refusals on one scale', () => {
    const fixture = TestBed.createComponent(DecisionChart);
    fixture.componentRef.setInput('months', [
      { month: '2026-01', submitted: 4, approved: 3, refused: 1, approvedAmount: 0 },
      { month: '2026-02', submitted: 2, approved: 2, refused: 0, approvedAmount: 0 },
    ]);

    const [january, february] = fixture.componentInstance.columns();

    expect(january.approvedHeight + january.refusedHeight).toBe(180);
    expect(february.approvedHeight).toBe(90);
  });
});
