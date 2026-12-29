import { EmploymentStatus, LoanProduct, LoanStatus, Recommendation, Role } from './models';

export const STATUS_LABELS: Record<LoanStatus, string> = {
  Draft: 'Brouillon',
  Submitted: 'Soumise',
  UnderReview: 'En analyse',
  PendingApproval: 'En approbation',
  Approved: 'Approuvée',
  Refused: 'Refusée',
  Withdrawn: 'Retirée',
};

export const PRODUCT_LABELS: Record<LoanProduct, string> = {
  Personal: 'Prêt personnel',
  Auto: 'Prêt auto',
  Renovation: 'Prêt rénovation',
};

export const EMPLOYMENT_LABELS: Record<EmploymentStatus, string> = {
  Permanent: 'Permanent',
  Contract: 'Contractuel',
  SelfEmployed: 'Travailleur autonome',
  Retired: 'Retraité',
  Unemployed: 'Sans emploi',
};

export const RECOMMENDATION_LABELS: Record<Recommendation, string> = {
  Approve: 'Approuver',
  ManualReview: 'Examen manuel',
  Refuse: 'Refuser',
};

export const ROLE_LABELS: Record<Role, string> = {
  applicant: 'Demandeur',
  analyst: 'Analyste',
  manager: 'Gestionnaire',
  admin: 'Administrateur',
};

export const AUDIT_ACTION_LABELS: Record<string, string> = {
  created: 'Création',
  updated: 'Modification',
  submitted: 'Soumission',
  withdrawn: 'Retrait',
  review_started: 'Prise en charge',
  recommended: 'Recommandation',
  approved: 'Approbation',
  refused: 'Refus',
  returned: "Retour à l'analyste",
};

/** Typed entries of a label map, for select lists. */
export function options<K extends string>(
  labels: Record<K, string>,
): { value: K; label: string }[] {
  return (Object.keys(labels) as K[]).map((value) => ({ value, label: labels[value] }));
}
