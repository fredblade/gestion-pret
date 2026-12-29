import { HttpClient, HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { catchError, Observable, tap, throwError } from 'rxjs';
import { Role, Session, User } from './models';

const STORAGE_KEY = 'gestion-pret.session';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly session = signal<Session | null>(restore());

  readonly user = computed<User | null>(() => this.session()?.user ?? null);
  readonly token = computed(() => this.session()?.token ?? null);

  hasRole(...roles: Role[]): boolean {
    return this.user()?.roles.some((role) => roles.includes(role)) ?? false;
  }

  /** The first screen that makes sense for the signed-in person. */
  homePath(): string {
    if (this.hasRole('manager')) return '/tableau-de-bord';
    if (this.hasRole('analyst', 'applicant')) return '/demandes';
    return '/politique';
  }

  login(email: string, password: string): Observable<Session> {
    return this.http
      .post<Session>('/api/auth/login', { email, password })
      .pipe(tap((s) => this.start(s)));
  }

  register(email: string, fullName: string, password: string): Observable<Session> {
    return this.http
      .post<Session>('/api/auth/register', { email, fullName, password })
      .pipe(tap((s) => this.start(s)));
  }

  logout(): void {
    sessionStorage.removeItem(STORAGE_KEY);
    this.session.set(null);
  }

  private start(session: Session): void {
    // sessionStorage: the token disappears with the tab. See docs/securite-fiabilite.md.
    sessionStorage.setItem(STORAGE_KEY, JSON.stringify(session));
    this.session.set(session);
  }
}

function restore(): Session | null {
  try {
    const session = JSON.parse(sessionStorage.getItem(STORAGE_KEY) ?? 'null') as Session | null;
    return session && new Date(session.expiresAt) > new Date() ? session : null;
  } catch {
    return null;
  }
}

export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const token = auth.token();
  const authorized = token
    ? request.clone({ setHeaders: { Authorization: `Bearer ${token}` } })
    : request;

  return next(authorized).pipe(
    catchError((error: HttpErrorResponse) => {
      if (error.status === 401 && token) {
        auth.logout();
        void router.navigate(['/connexion']);
      }
      return throwError(() => error);
    }),
  );
};

/** Hides screens a role has no use for. The API enforces the real permissions. */
export function requireRole(...roles: Role[]): CanActivateFn {
  return () => {
    const auth = inject(AuthService);
    const router = inject(Router);
    if (!auth.user()) return router.parseUrl('/connexion');
    return auth.hasRole(...roles) || router.parseUrl(auth.homePath());
  };
}
