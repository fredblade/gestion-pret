import { CurrencyPipe, PercentPipe } from '@angular/common';
import { Component, input } from '@angular/core';
import { RECOMMENDATION_LABELS } from '../core/labels';
import { ScoreResult } from '../core/models';

@Component({
  selector: 'app-score-explanation',
  imports: [CurrencyPipe, PercentPipe],
  template: `
    @let result = evaluation();
    <div class="score-head">
      <p class="score">
        <strong>{{ result.score }}</strong> / 100
      </p>
      <p>
        Avis du moteur : <strong>{{ labels[result.recommendation] }}</strong><br />
        <span class="hint">
          Approbation à partir de {{ result.approveAt }}, examen manuel à partir de
          {{ result.reviewAt }}. Politique version {{ result.policyVersion }}. Paiement estimé :
          {{ result.monthlyPayment | currency }} par mois à
          {{ result.annualRate | percent: '1.1-2' }}.
        </span>
      </p>
    </div>
    <table>
      <thead>
        <tr>
          <th>Règle</th>
          <th>Valeur</th>
          <th>Tranche atteinte</th>
          <th class="num">Points</th>
        </tr>
      </thead>
      <tbody>
        @for (rule of result.rules; track rule.code) {
          <tr [class.knockout]="rule.knockout">
            <td>{{ rule.label }}</td>
            <td>{{ rule.displayValue }}</td>
            <td>
              {{ rule.band }}
              @if (rule.knockout) {
                <strong class="tag danger">Éliminatoire</strong>
              }
            </td>
            <td class="num">
              <span class="meter" aria-hidden="true">
                <span [style.width.%]="(100 * rule.points) / rule.maxPoints"></span>
              </span>
              {{ rule.points }} / {{ rule.maxPoints }}
            </td>
          </tr>
        }
      </tbody>
    </table>
  `,
})
export class ScoreExplanation {
  readonly evaluation = input.required<ScoreResult>();
  protected readonly labels = RECOMMENDATION_LABELS;
}
