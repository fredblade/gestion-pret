import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import {
  ActivatedRouteSnapshot,
  provideRouter,
  RouterStateSnapshot,
  UrlTree,
} from '@angular/router';
import { authInterceptor, AuthService, requireRole } from './auth';
import { Role } from './models';

function session(roles: Role[]) {
  return {
    token: 'jeton',
    expiresAt: new Date(Date.now() + 3_600_000).toISOString(),
    user: { id: '1', email: 'a@test.local', fullName: 'Test', roles },
  };
}

describe('authentication', () => {
  let http: HttpTestingController;
  let auth: AuthService;

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'connexion', children: [] }]),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(AuthService);
  });

  function signIn(roles: Role[]): void {
    auth.login('a@test.local', 'secret').subscribe();
    http.expectOne('/api/auth/login').flush(session(roles));
  }

  const guard = (...roles: Role[]) =>
    TestBed.runInInjectionContext(() =>
      requireRole(...roles)({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot),
    );

  it('sends the token once signed in', () => {
    signIn(['analyst']);
    TestBed.inject(HttpClient).get('/api/applications').subscribe();

    expect(http.expectOne('/api/applications').request.headers.get('Authorization')).toBe(
      'Bearer jeton',
    );
  });

  it('forgets the session when the server rejects the token', () => {
    signIn(['analyst']);
    TestBed.inject(HttpClient)
      .get('/api/applications')
      .subscribe({ error: () => undefined });
    http.expectOne('/api/applications').flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(auth.user()).toBeNull();
    expect(sessionStorage.length).toBe(0);
  });

  it('opens each role on its own screen', () => {
    signIn(['manager']);
    expect(auth.homePath()).toBe('/tableau-de-bord');
  });

  it('redirects visitors to the sign-in screen', () => {
    expect(String(guard('manager') as UrlTree)).toBe('/connexion');
  });

  it('keeps a role out of screens it has no use for', () => {
    signIn(['applicant']);

    expect(String(guard('manager') as UrlTree)).toBe('/demandes');
    expect(guard('applicant')).toBe(true);
  });
});
