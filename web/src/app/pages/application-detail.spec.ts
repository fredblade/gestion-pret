import { registerLocaleData } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import localeFr from '@angular/common/locales/fr-CA';
import { LOCALE_ID } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ApplicationDetail, LoanAction } from '../core/models';
import { ApplicationDetailPage } from './application-detail';

registerLocaleData(localeFr);

function file(allowedActions: LoanAction[], staff: boolean): ApplicationDetail {
  return {
    id: 'a1',
    number: 'PR-2026-000001',
    applicantId: 'u1',
    applicantName: 'Dominique',
    status: 'PendingApproval',
    product: 'Auto',
    amount: 20000,
    termMonths: 60,
    purpose: 'Véhicule',
    annualGrossIncome: 90000,
    monthlyHousingCost: 1500,
    monthlyDebtPayments: 200,
    employmentStatus: 'Permanent',
    employmentMonths: 60,
    createdAt: '2026-03-01T12:00:00Z',
    submittedAt: '2026-03-01T12:00:00Z',
    decidedAt: null,
    version: 7,
    allowedActions,
    assessment: staff
      ? {
          creditScore: 700,
          latePayments: 0,
          analystName: 'Ariane',
          recommendsApproval: true,
          analystComment: 'Bon dossier.',
          decidedByName: null,
          decisionComment: null,
          isOverride: false,
          evaluation: {
            policyVersion: 1,
            score: 81,
            recommendation: 'Approve',
            monthlyPayment: 399.81,
            annualRate: 0.074,
            approveAt: 72,
            reviewAt: 50,
            rules: [
              {
                code: 'COTE',
                label: 'Cote de crédit',
                value: 700,
                displayValue: '700',
                band: 'de 650 à moins de 720',
                points: 18,
                maxPoints: 25,
                knockout: false,
              },
            ],
          },
        }
      : null,
  };
}

describe('ApplicationDetailPage', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: LOCALE_ID, useValue: 'fr-CA' },
      ],
    });
  });

  async function render(detail: ApplicationDetail) {
    const fixture = TestBed.createComponent(ApplicationDetailPage);
    fixture.componentRef.setInput('id', 'a1');
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne('/api/applications/a1').flush(detail);
    if (detail.assessment) {
      http.expectOne('/api/applications/a1/audit').flush({ chainValid: true, entries: [] });
    }
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const buttons = () => [...element.querySelectorAll('button')];
    return { element, buttons, http, fixture };
  }

  it('offers only the actions the server allows and explains the score to staff', async () => {
    const { element, buttons } = await render(file(['Approve', 'Refuse'], true));

    expect(buttons().map((b) => b.textContent?.trim())).toEqual(['Approuver', 'Refuser']);
    expect(element.textContent).toContain('Explication du score');
    expect(element.textContent).toContain('18 / 25');
  });

  it('shows an applicant neither the score nor the audit trail', async () => {
    const { element, buttons } = await render(file([], false));

    expect(buttons()).toHaveLength(0);
    expect(element.textContent).not.toContain('Explication du score');
    expect(element.textContent).not.toContain("Journal d'audit");
  });

  it('asks for a comment before sending a decision', async () => {
    const { element, buttons, http, fixture } = await render(file(['Approve'], true));

    buttons()[0].click();
    await fixture.whenStable();

    expect(element.textContent).toContain('Un commentaire est requis');
    http.expectNone('/api/applications/a1/decision');
  });

  it('keeps a comment being typed when the finished action did not use it', async () => {
    const { element, buttons, http, fixture } = await render(file(['StartReview', 'Recommend'], true));
    const textarea = element.querySelector('textarea')!;

    buttons()[0].click();
    textarea.value = 'Saisie en cours';
    textarea.dispatchEvent(new Event('input'));
    http.expectOne('/api/applications/a1/start-review').flush(file(['Recommend'], true));
    http.expectOne('/api/applications/a1/audit').flush({ chainValid: true, entries: [] });
    await fixture.whenStable();

    expect(element.querySelector('textarea')!.value).toBe('Saisie en cours');
  });
});
