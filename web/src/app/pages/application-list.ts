import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api';
import { AuthService } from '../core/auth';
import { errorMessage } from '../core/errors';
import { options, PRODUCT_LABELS, RECOMMENDATION_LABELS, STATUS_LABELS } from '../core/labels';
import { ApplicationSummary, LoanStatus, Page } from '../core/models';

@Component({
  imports: [FormsModule, RouterLink, CurrencyPipe, DatePipe],
  template: `
    <div class="heading">
      <h1>{{ staff() ? 'File de travail' : 'Mes demandes' }}</h1>
      @if (auth.hasRole('applicant')) {
        <a class="button" routerLink="/demandes/nouvelle">Nouvelle demande</a>
      }
    </div>

    <form class="filters" (ngSubmit)="load(1)">
      <label>
        Statut
        <select name="status" [(ngModel)]="status" (ngModelChange)="load(1)">
          <option value="">Tous</option>
          @for (option of statuses; track option.value) {
            <option [value]="option.value">{{ option.label }}</option>
          }
        </select>
      </label>
      @if (staff()) {
        <label
          >Recherche <input name="search" [(ngModel)]="search" placeholder="Numéro ou nom"
        /></label>
      }
      <label>
        Tri
        <select name="sort" [(ngModel)]="sort" (ngModelChange)="load(1)">
          <option value="-createdAt">Plus récentes</option>
          <option value="submittedAt">En attente depuis le plus longtemps</option>
          <option value="-amount">Montant décroissant</option>
        </select>
      </label>
      <button type="submit" class="secondary">Filtrer</button>
    </form>

    @if (error()) {
      <p class="error" role="alert">{{ error() }}</p>
    }

    @if (result(); as page) {
      <div class="card table-wrap">
        <table>
          <thead>
            <tr>
              <th>Numéro</th>
              @if (staff()) {
                <th>Demandeur</th>
              }
              <th>Produit</th>
              <th class="num">Montant</th>
              <th>Statut</th>
              <th>Soumise le</th>
              @if (staff()) {
                <th class="num">Score</th>
                <th>Avis du moteur</th>
                <th>Analyste</th>
              }
            </tr>
          </thead>
          <tbody>
            @for (item of page.items; track item.id) {
              <tr>
                <td>
                  <a [routerLink]="['/demandes', item.id]">{{ item.number }}</a>
                </td>
                @if (staff()) {
                  <td>{{ item.applicantName }}</td>
                }
                <td>{{ products[item.product] }}</td>
                <td class="num">{{ item.amount | currency }}</td>
                <td>
                  <span class="tag" [attr.data-status]="item.status">{{
                    statusLabels[item.status]
                  }}</span>
                </td>
                <td>{{ item.submittedAt ? (item.submittedAt | date: 'yyyy-MM-dd') : '—' }}</td>
                @if (staff()) {
                  <td class="num">{{ item.score ?? '—' }}</td>
                  <td>{{ item.recommendation ? recommendations[item.recommendation] : '—' }}</td>
                  <td>{{ item.analystName ?? '—' }}</td>
                }
              </tr>
            } @empty {
              <tr>
                <td [attr.colspan]="staff() ? 9 : 5">Aucune demande.</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
      <div class="pager">
        <button
          type="button"
          class="secondary"
          [disabled]="page.page <= 1"
          (click)="load(page.page - 1)"
        >
          Précédent
        </button>
        <span>Page {{ page.page }} de {{ pageCount() }} ({{ page.total }} demandes)</span>
        <button
          type="button"
          class="secondary"
          [disabled]="page.page >= pageCount()"
          (click)="load(page.page + 1)"
        >
          Suivant
        </button>
      </div>
    }
  `,
})
export class ApplicationListPage implements OnInit {
  protected readonly auth = inject(AuthService);
  private readonly api = inject(ApiService);

  protected readonly products = PRODUCT_LABELS;
  protected readonly statusLabels = STATUS_LABELS;
  protected readonly recommendations = RECOMMENDATION_LABELS;
  protected readonly statuses = options(STATUS_LABELS);
  protected readonly staff = computed(() => this.auth.hasRole('analyst', 'manager'));

  protected status: LoanStatus | '' = '';
  protected search = '';
  protected sort = '-createdAt';

  protected readonly result = signal<Page<ApplicationSummary> | null>(null);
  protected readonly error = signal('');
  protected readonly pageCount = computed(() => {
    const page = this.result();
    return page ? Math.max(1, Math.ceil(page.total / page.pageSize)) : 1;
  });

  ngOnInit(): void {
    // Each role opens on what it has to act on.
    if (this.auth.hasRole('manager')) this.status = 'PendingApproval';
    else if (this.auth.hasRole('analyst')) this.status = 'Submitted';
    if (this.staff()) this.sort = 'submittedAt';
    this.load(1);
  }

  protected load(page: number): void {
    this.api
      .applications({
        page,
        pageSize: 15,
        status: this.status,
        search: this.search,
        sort: this.sort,
      })
      .subscribe({
        next: (result) => {
          this.result.set(result);
          this.error.set('');
        },
        error: (e: unknown) => this.error.set(errorMessage(e)),
      });
  }
}
