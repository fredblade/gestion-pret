import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import {
  ApplicationDetail,
  ApplicationSummary,
  Audit,
  Dashboard,
  LoanDetails,
  LoanStatus,
  Page,
  Policy,
  PolicyDefinition,
  PolicyImpact,
  Role,
  User,
} from './models';

export interface ListQuery {
  page: number;
  pageSize: number;
  status?: LoanStatus | '';
  search?: string;
  sort?: string;
}

@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);

  applications(query: ListQuery): Observable<Page<ApplicationSummary>> {
    let params = new HttpParams();
    for (const [key, value] of Object.entries(query)) {
      if (value !== undefined && value !== '') params = params.set(key, value);
    }
    return this.http.get<Page<ApplicationSummary>>('/api/applications', { params });
  }

  application(id: string): Observable<ApplicationDetail> {
    return this.http.get<ApplicationDetail>(`/api/applications/${id}`);
  }

  create(details: LoanDetails): Observable<ApplicationDetail> {
    return this.http.post<ApplicationDetail>('/api/applications', details);
  }

  update(id: string, version: number, details: LoanDetails): Observable<ApplicationDetail> {
    return this.http.put<ApplicationDetail>(`/api/applications/${id}`, { version, details });
  }

  act(id: string, action: string, body: { version: number; approve?: boolean; comment?: string }) {
    return this.http.post<ApplicationDetail>(`/api/applications/${id}/${action}`, body);
  }

  audit(id: string): Observable<Audit> {
    return this.http.get<Audit>(`/api/applications/${id}/audit`);
  }

  dashboard(): Observable<Dashboard> {
    return this.http.get<Dashboard>('/api/reporting/dashboard');
  }

  exportFile(format: 'csv' | 'xlsx'): Observable<Blob> {
    return this.http.get(`/api/reporting/applications.${format}`, { responseType: 'blob' });
  }

  policies(): Observable<Policy[]> {
    return this.http.get<Policy[]>('/api/scoring-policies');
  }

  policyImpact(definition: PolicyDefinition): Observable<PolicyImpact> {
    return this.http.post<PolicyImpact>('/api/scoring-policies/impact', { definition });
  }

  publishPolicy(definition: PolicyDefinition, changeNote: string): Observable<Policy> {
    return this.http.post<Policy>('/api/scoring-policies', { definition, changeNote });
  }

  users(page: number): Observable<Page<User>> {
    return this.http.get<Page<User>>('/api/users', { params: { page, pageSize: 20 } });
  }

  setRoles(id: string, roles: Role[]): Observable<User> {
    return this.http.put<User>(`/api/users/${id}/roles`, { roles });
  }
}
