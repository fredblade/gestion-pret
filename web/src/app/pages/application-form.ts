import { Component, inject, input, OnInit, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ApiService } from '../core/api';
import { errorMessage } from '../core/errors';
import { EMPLOYMENT_LABELS, options, PRODUCT_LABELS } from '../core/labels';
import { EmploymentStatus, LoanProduct } from '../core/models';

/** Mirrors ProductLimits on the server, which remains the authority. */
export const PRODUCT_LIMITS: Record<
  LoanProduct,
  { min: number; max: number; minTerm: number; maxTerm: number }
> = {
  Personal: { min: 1000, max: 50000, minTerm: 6, maxTerm: 60 },
  Auto: { min: 5000, max: 100000, minTerm: 12, maxTerm: 96 },
  Renovation: { min: 5000, max: 150000, minTerm: 12, maxTerm: 120 },
};

@Component({
  imports: [ReactiveFormsModule, RouterLink],
  template: `
    <h1>{{ id() ? 'Modifier le brouillon' : 'Nouvelle demande de prêt' }}</h1>
    <form class="card" [formGroup]="form" (ngSubmit)="save()">
      <fieldset>
        <legend>Le prêt</legend>
        <label>
          Produit
          <select formControlName="product">
            @for (option of products; track option.value) {
              <option [value]="option.value">{{ option.label }}</option>
            }
          </select>
        </label>
        <label>Montant ($) <input type="number" formControlName="amount" /></label>
        <label>Durée (mois) <input type="number" formControlName="termMonths" /></label>
        <p class="hint">
          De {{ limit().min }} $ à {{ limit().max }} $, sur {{ limit().minTerm }} à
          {{ limit().maxTerm }} mois.
        </p>
        <label>But du prêt <input formControlName="purpose" maxlength="500" /></label>
      </fieldset>
      <fieldset>
        <legend>Votre situation</legend>
        <label
          >Revenu annuel brut ($) <input type="number" formControlName="annualGrossIncome"
        /></label>
        <label
          >Coût mensuel du logement ($) <input type="number" formControlName="monthlyHousingCost"
        /></label>
        <label
          >Autres paiements de dettes par mois ($)
          <input type="number" formControlName="monthlyDebtPayments"
        /></label>
        <label>
          Statut d'emploi
          <select formControlName="employmentStatus">
            @for (option of employment; track option.value) {
              <option [value]="option.value">{{ option.label }}</option>
            }
          </select>
        </label>
        <label
          >Ancienneté dans l'emploi actuel (mois)
          <input type="number" formControlName="employmentMonths"
        /></label>
      </fieldset>
      @if (error()) {
        <p class="error" role="alert">{{ error() }}</p>
      }
      <div class="actions">
        <button type="submit" [disabled]="busy()">Enregistrer le brouillon</button>
        <a routerLink="/demandes">Annuler</a>
      </div>
    </form>
  `,
})
export class ApplicationFormPage implements OnInit {
  readonly id = input<string>();

  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  private version = 0;

  protected readonly products = options(PRODUCT_LABELS);
  protected readonly employment = options(EMPLOYMENT_LABELS);
  protected readonly busy = signal(false);
  protected readonly error = signal('');

  readonly form = inject(FormBuilder).nonNullable.group({
    product: ['Auto' as LoanProduct, Validators.required],
    amount: [15000, [Validators.required, Validators.min(1000), Validators.max(150000)]],
    termMonths: [60, [Validators.required, Validators.min(6), Validators.max(120)]],
    purpose: ['', [Validators.required, Validators.minLength(3)]],
    annualGrossIncome: [60000, [Validators.required, Validators.min(1)]],
    monthlyHousingCost: [1200, [Validators.required, Validators.min(0)]],
    monthlyDebtPayments: [0, [Validators.required, Validators.min(0)]],
    employmentStatus: ['Permanent' as EmploymentStatus, Validators.required],
    employmentMonths: [24, [Validators.required, Validators.min(0)]],
  });

  protected limit() {
    return PRODUCT_LIMITS[this.form.controls.product.value];
  }

  ngOnInit(): void {
    const id = this.id();
    if (!id) return;
    this.api.application(id).subscribe({
      next: (application) => {
        this.version = application.version;
        this.form.patchValue(application);
      },
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }

  save(): void {
    if (this.form.invalid) {
      this.error.set('Certains champs sont manquants ou hors limites.');
      return;
    }

    this.busy.set(true);
    const details = this.form.getRawValue();
    const id = this.id();
    const request = id ? this.api.update(id, this.version, details) : this.api.create(details);
    request.subscribe({
      next: (saved) => void this.router.navigate(['/demandes', saved.id]),
      error: (e: unknown) => {
        this.error.set(errorMessage(e));
        this.busy.set(false);
      },
    });
  }
}
