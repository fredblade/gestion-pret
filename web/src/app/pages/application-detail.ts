import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, inject, input, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api';
import { errorMessage } from '../core/errors';
import {
  AUDIT_ACTION_LABELS,
  EMPLOYMENT_LABELS,
  PRODUCT_LABELS,
  STATUS_LABELS,
} from '../core/labels';
import { ApplicationDetail, Audit, LoanAction } from '../core/models';
import { ScoreExplanation } from '../shared/score-explanation';

interface ActionButton {
  action: LoanAction;
  label: string;
  path: string;
  approve?: boolean;
  needsComment?: boolean;
  style?: string;
}

/** One button per possible action; Recommend yields two (for or against). */
const BUTTONS: ActionButton[] = [
  { action: 'Submit', label: 'Soumettre la demande', path: 'submit' },
  { action: 'Withdraw', label: 'Retirer la demande', path: 'withdraw', style: 'secondary' },
  { action: 'StartReview', label: 'Prendre en charge', path: 'start-review' },
  {
    action: 'Recommend',
    label: "Recommander l'approbation",
    path: 'recommendation',
    approve: true,
    needsComment: true,
  },
  {
    action: 'Recommend',
    label: 'Recommander le refus',
    path: 'recommendation',
    approve: false,
    needsComment: true,
    style: 'danger',
  },
  { action: 'Approve', label: 'Approuver', path: 'decision', approve: true, needsComment: true },
  {
    action: 'Refuse',
    label: 'Refuser',
    path: 'decision',
    approve: false,
    needsComment: true,
    style: 'danger',
  },
  {
    action: 'ReturnToAnalyst',
    label: "Retourner à l'analyste",
    path: 'return',
    needsComment: true,
    style: 'secondary',
  },
];

@Component({
  imports: [FormsModule, RouterLink, CurrencyPipe, DatePipe, ScoreExplanation],
  templateUrl: './application-detail.html',
})
export class ApplicationDetailPage implements OnInit {
  readonly id = input.required<string>();

  private readonly api = inject(ApiService);

  protected readonly products = PRODUCT_LABELS;
  protected readonly statuses = STATUS_LABELS;
  protected readonly employment = EMPLOYMENT_LABELS;
  protected readonly auditLabels = AUDIT_ACTION_LABELS;

  protected readonly application = signal<ApplicationDetail | null>(null);
  protected readonly audit = signal<Audit | null>(null);
  protected readonly error = signal('');
  protected readonly busy = signal(false);
  protected comment = '';

  ngOnInit(): void {
    this.load();
  }

  protected buttons(application: ApplicationDetail): ActionButton[] {
    return BUTTONS.filter((button) => application.allowedActions.includes(button.action));
  }

  protected run(button: ActionButton, application: ApplicationDetail): void {
    if (button.needsComment && !this.comment.trim()) {
      this.error.set('Un commentaire est requis pour cette action.');
      return;
    }

    this.busy.set(true);
    this.api
      .act(application.id, button.path, {
        version: application.version,
        approve: button.approve,
        comment: button.needsComment ? this.comment : undefined,
      })
      .subscribe({
        next: (updated) => {
          // Keep what is being typed when the action did not use it.
          if (button.needsComment) this.comment = '';
          this.busy.set(false);
          this.show(updated);
        },
        error: (e: unknown) => {
          this.busy.set(false);
          this.error.set(errorMessage(e));
        },
      });
  }

  private load(): void {
    this.api.application(this.id()).subscribe({
      next: (application) => this.show(application),
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }

  private show(application: ApplicationDetail): void {
    this.application.set(application);
    this.error.set('');
    // The server sends an assessment only to staff, who are also the only ones with an audit view.
    if (application.assessment) {
      this.api.audit(application.id).subscribe((audit) => this.audit.set(audit));
    }
  }
}
