import { DatePipe } from '@angular/common';
import { Component, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../core/api';
import { AuthService } from '../core/auth';
import { errorMessage } from '../core/errors';
import { options, PRODUCT_LABELS } from '../core/labels';
import { Policy, PolicyDefinition, PolicyImpact } from '../core/models';

@Component({
  imports: [FormsModule, DatePipe],
  template: `
    <h1>Politique de crédit</h1>
    @if (error()) {
      <p class="error" role="alert">{{ error() }}</p>
    }
    @if (message()) {
      <p class="success" role="status">{{ message() }}</p>
    }

    @if (draft(); as policy) {
      <section class="card">
        <h2>Version {{ policies()[0].version }} en vigueur</h2>
        <p class="hint">
          {{ policies()[0].changeNote }} — {{ policies()[0].createdByName }},
          {{ policies()[0].createdAt | date: 'yyyy-MM-dd' }}
        </p>
        <fieldset [disabled]="!editable()">
          <legend>Seuils et taux</legend>
          <label
            >Approbation à partir de <input type="number" [(ngModel)]="policy.approveAt"
          /></label>
          <label
            >Examen manuel à partir de <input type="number" [(ngModel)]="policy.reviewAt"
          /></label>
          @for (product of products; track product.value) {
            <label>
              Taux annuel — {{ product.label }}
              <input type="number" step="0.001" [(ngModel)]="policy.annualRates[product.value]" />
            </label>
          }
        </fieldset>
        @for (rule of policy.rules; track rule.code) {
          <fieldset [disabled]="!editable()">
            <legend>{{ rule.label }}</legend>
            <table>
              <thead>
                <tr>
                  <th>Tranche : moins de</th>
                  <th>Points</th>
                  <th>Éliminatoire</th>
                </tr>
              </thead>
              <tbody>
                @for (band of rule.bands; track $index) {
                  <tr>
                    <td>
                      @if (band.upTo === null) {
                        le reste
                      } @else {
                        <input
                          type="number"
                          step="any"
                          [(ngModel)]="band.upTo"
                          [attr.aria-label]="'Borne ' + rule.code"
                        />
                      }
                    </td>
                    <td>
                      <input
                        type="number"
                        [(ngModel)]="band.points"
                        [attr.aria-label]="'Points ' + rule.code"
                      />
                    </td>
                    <td>
                      <input
                        type="checkbox"
                        [(ngModel)]="band.knockout"
                        [attr.aria-label]="'Éliminatoire ' + rule.code"
                      />
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </fieldset>
        }
        @if (editable()) {
          <div class="actions">
            <button type="button" class="secondary" (click)="simulate(policy)">
              Simuler l'impact
            </button>
          </div>
        }
        @if (impact(); as i) {
          <h3>
            Impact sur {{ i.applications }} demandes soumises : {{ i.changed }} changeraient d'avis
          </h3>
          <table>
            <thead>
              <tr>
                <th>Politique</th>
                <th class="num">Approuver</th>
                <th class="num">Examen</th>
                <th class="num">Refuser</th>
                <th class="num">Score moyen</th>
              </tr>
            </thead>
            <tbody>
              <tr>
                <td>En vigueur</td>
                <td class="num">{{ i.current.approve }}</td>
                <td class="num">{{ i.current.manualReview }}</td>
                <td class="num">{{ i.current.refuse }}</td>
                <td class="num">{{ i.current.averageScore }}</td>
              </tr>
              <tr>
                <td>Proposée</td>
                <td class="num">{{ i.proposed.approve }}</td>
                <td class="num">{{ i.proposed.manualReview }}</td>
                <td class="num">{{ i.proposed.refuse }}</td>
                <td class="num">{{ i.proposed.averageScore }}</td>
              </tr>
            </tbody>
          </table>
        }
        @if (editable()) {
          <label>Motif du changement <input [(ngModel)]="changeNote" maxlength="500" /></label>
          <button type="button" (click)="publish(policy)">Publier une nouvelle version</button>
        }
      </section>
    }
  `,
})
export class PolicyPage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly auth = inject(AuthService);

  protected readonly products = options(PRODUCT_LABELS);
  protected readonly policies = signal<Policy[]>([]);
  protected readonly draft = signal<PolicyDefinition | null>(null);
  protected readonly impact = signal<PolicyImpact | null>(null);
  protected readonly error = signal('');
  protected readonly message = signal('');
  protected changeNote = '';

  protected editable(): boolean {
    return this.auth.hasRole('admin');
  }

  ngOnInit(): void {
    this.load();
  }

  protected simulate(definition: PolicyDefinition): void {
    this.api.policyImpact(definition).subscribe({
      next: (impact) => {
        this.impact.set(impact);
        this.error.set('');
      },
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }

  protected publish(definition: PolicyDefinition): void {
    this.api.publishPolicy(definition, this.changeNote).subscribe({
      next: (policy) => {
        this.message.set(`Version ${policy.version} publiée.`);
        this.changeNote = '';
        this.impact.set(null);
        this.load();
      },
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }

  private load(): void {
    this.api.policies().subscribe({
      next: (policies) => {
        this.policies.set(policies);
        this.draft.set(structuredClone(policies[0].definition));
        this.error.set('');
      },
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }
}
