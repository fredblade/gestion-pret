import { HttpErrorResponse } from '@angular/common/http';
import { errorMessage } from './errors';

describe('errorMessage', () => {
  const failure = (status: number, error?: unknown) => new HttpErrorResponse({ status, error });

  it('shows the business reason given by the API', () => {
    expect(errorMessage(failure(403, { detail: 'Séparation des tâches.' }))).toBe(
      'Séparation des tâches.',
    );
  });

  it('joins field validation errors', () => {
    expect(
      errorMessage(failure(400, { errors: { Amount: ['Trop bas.'], Purpose: ['Requis.'] } })),
    ).toBe('Trop bas. Requis.');
  });

  it('explains rate limiting and outages', () => {
    expect(errorMessage(failure(429))).toContain('Patientez');
    expect(errorMessage(failure(0))).toContain('ne répond pas');
  });
});
