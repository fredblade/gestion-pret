export type Role = 'applicant' | 'analyst' | 'manager' | 'admin';
export type LoanStatus =
  'Draft' | 'Submitted' | 'UnderReview' | 'PendingApproval' | 'Approved' | 'Refused' | 'Withdrawn';
export type LoanProduct = 'Personal' | 'Auto' | 'Renovation';
export type EmploymentStatus = 'Permanent' | 'Contract' | 'SelfEmployed' | 'Retired' | 'Unemployed';
export type LoanAction =
  'Submit' | 'Withdraw' | 'StartReview' | 'Recommend' | 'Approve' | 'Refuse' | 'ReturnToAnalyst';
export type Recommendation = 'Approve' | 'ManualReview' | 'Refuse';

export interface User {
  id: string;
  email: string;
  fullName: string;
  roles: Role[];
}
export interface Session {
  token: string;
  expiresAt: string;
  user: User;
}
export interface Page<T> {
  items: T[];
  page: number;
  pageSize: number;
  total: number;
}

export interface LoanDetails {
  product: LoanProduct;
  amount: number;
  termMonths: number;
  purpose: string;
  annualGrossIncome: number;
  monthlyHousingCost: number;
  monthlyDebtPayments: number;
  employmentStatus: EmploymentStatus;
  employmentMonths: number;
}

export interface ApplicationSummary {
  id: string;
  number: string;
  applicantName: string;
  product: LoanProduct;
  amount: number;
  termMonths: number;
  status: LoanStatus;
  createdAt: string;
  submittedAt: string | null;
  analystName: string | null;
  score: number | null;
  recommendation: Recommendation | null;
}

export interface RuleResult {
  code: string;
  label: string;
  value: number;
  displayValue: string;
  band: string;
  points: number;
  maxPoints: number;
  knockout: boolean;
}

export interface ScoreResult {
  policyVersion: number;
  score: number;
  recommendation: Recommendation;
  monthlyPayment: number;
  annualRate: number;
  approveAt: number;
  reviewAt: number;
  rules: RuleResult[];
}

export interface Assessment {
  creditScore: number | null;
  latePayments: number | null;
  evaluation: ScoreResult | null;
  analystName: string | null;
  recommendsApproval: boolean | null;
  analystComment: string | null;
  decidedByName: string | null;
  decisionComment: string | null;
  isOverride: boolean;
}

export interface ApplicationDetail extends LoanDetails {
  id: string;
  number: string;
  applicantId: string;
  applicantName: string;
  status: LoanStatus;
  createdAt: string;
  submittedAt: string | null;
  decidedAt: string | null;
  version: number;
  allowedActions: LoanAction[];
  assessment: Assessment | null;
}

export interface AuditLine {
  sequence: number;
  at: string;
  actorName: string;
  action: string;
  fromStatus: LoanStatus | null;
  toStatus: LoanStatus | null;
  hash: string;
}
export interface Audit {
  chainValid: boolean;
  entries: AuditLine[];
}

export interface CountByKey {
  key: string;
  count: number;
}
export interface MonthActivity {
  month: string;
  submitted: number;
  approved: number;
  refused: number;
  approvedAmount: number;
}
export interface Dashboard {
  submitted: number;
  pending: number;
  approved: number;
  refused: number;
  approvalRate: number;
  approvedAmount: number;
  medianDaysToDecision: number;
  overrides: number;
  byStatus: CountByKey[];
  scoreBuckets: CountByKey[];
  monthly: MonthActivity[];
}

export interface ScoreBand {
  upTo: number | null;
  points: number;
  knockout: boolean;
}
export interface ScoringRule {
  code: string;
  label: string;
  metric: string;
  bands: ScoreBand[];
}
export interface PolicyDefinition {
  annualRates: Record<LoanProduct, number>;
  rules: ScoringRule[];
  approveAt: number;
  reviewAt: number;
}
export interface Policy {
  version: number;
  definition: PolicyDefinition;
  changeNote: string;
  createdByName: string;
  createdAt: string;
}
export interface RecommendationCounts {
  approve: number;
  manualReview: number;
  refuse: number;
  averageScore: number;
}
export interface PolicyImpact {
  applications: number;
  changed: number;
  current: RecommendationCounts;
  proposed: RecommendationCounts;
}
