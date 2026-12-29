import { CurrencyPipe, DecimalPipe, PercentPipe } from '@angular/common';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { ApiService } from '../core/api';
import { errorMessage } from '../core/errors';
import { STATUS_LABELS } from '../core/labels';
import { Dashboard, LoanStatus } from '../core/models';
import { BarList } from '../shared/bar-list';
import { DecisionChart } from '../shared/decision-chart';

@Component({
  imports: [CurrencyPipe, DecimalPipe, PercentPipe, BarList, DecisionChart],
  template: `
    <div class="heading">
      <h1>Tableau de bord</h1>
      <div class="actions">
        <button type="button" class="secondary" (click)="download('csv')">Exporter en CSV</button>
        <button type="button" class="secondary" (click)="download('xlsx')">
          Exporter vers Excel
        </button>
      </div>
    </div>
    @if (error()) {
      <p class="error" role="alert">{{ error() }}</p>
    }

    @if (data(); as d) {
      <div class="tiles">
        <div class="card">
          <span>Demandes soumises</span><strong>{{ d.submitted }}</strong>
        </div>
        <div class="card">
          <span>En cours de traitement</span><strong>{{ d.pending }}</strong>
        </div>
        <div class="card">
          <span>Taux d'approbation</span><strong>{{ d.approvalRate | percent: '1.0-1' }}</strong>
        </div>
        <div class="card">
          <span>Montant approuvé</span
          ><strong>{{ d.approvedAmount | currency: 'CAD' : 'symbol-narrow' : '1.0-0' }}</strong>
        </div>
        <div class="card">
          <span>Délai médian de décision</span><strong>{{ d.medianDaysToDecision | number: '1.0-1' }} j</strong>
        </div>
        <div class="card">
          <span>Dérogations au score</span><strong>{{ d.overrides }}</strong>
        </div>
      </div>

      <section class="card">
        <h2>Décisions par mois (12 derniers mois)</h2>
        <app-decision-chart [months]="d.monthly" />
        <details>
          <summary>Voir les données</summary>
          <table>
            <thead>
              <tr>
                <th>Mois</th>
                <th class="num">Soumises</th>
                <th class="num">Approuvées</th>
                <th class="num">Refusées</th>
                <th class="num">Montant approuvé</th>
              </tr>
            </thead>
            <tbody>
              @for (m of d.monthly; track m.month) {
                <tr>
                  <td>{{ m.month }}</td>
                  <td class="num">{{ m.submitted }}</td>
                  <td class="num">{{ m.approved }}</td>
                  <td class="num">{{ m.refused }}</td>
                  <td class="num">{{ m.approvedAmount | currency }}</td>
                </tr>
              }
            </tbody>
          </table>
        </details>
      </section>

      <div class="columns">
        <section class="card">
          <h2>Demandes par statut</h2>
          <app-bar-list [bars]="statusBars()" />
        </section>
        <section class="card">
          <h2>Répartition des scores</h2>
          <app-bar-list [bars]="scoreBars()" />
        </section>
      </div>
    }
  `,
})
export class DashboardPage implements OnInit {
  private readonly api = inject(ApiService);

  protected readonly data = signal<Dashboard | null>(null);
  protected readonly error = signal('');
  protected readonly statusBars = computed(() =>
    (this.data()?.byStatus ?? []).map((s) => ({
      label: STATUS_LABELS[s.key as LoanStatus],
      value: s.count,
    })),
  );
  protected readonly scoreBars = computed(() =>
    (this.data()?.scoreBuckets ?? []).map((s) => ({ label: s.key, value: s.count })),
  );

  ngOnInit(): void {
    this.api.dashboard().subscribe({
      next: (d) => this.data.set(d),
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }

  /** Downloaded through HttpClient so that the request carries the token. */
  protected download(format: 'csv' | 'xlsx'): void {
    this.api.exportFile(format).subscribe({
      next: (blob) => {
        const link = document.createElement('a');
        link.href = URL.createObjectURL(blob);
        link.download = `demandes.${format}`;
        link.click();
        URL.revokeObjectURL(link.href);
      },
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }
}
