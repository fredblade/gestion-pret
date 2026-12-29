import { HttpErrorResponse } from '@angular/common/http';

/** A sentence for the user from an RFC 9457 problem response. */
export function errorMessage(error: unknown): string {
  if (!(error instanceof HttpErrorResponse)) return 'Une erreur inattendue est survenue.';
  if (error.status === 0) return 'Le serveur ne répond pas.';
  if (error.status === 429) return 'Trop de tentatives. Patientez une minute.';

  const problem = error.error as { detail?: string; errors?: Record<string, string[]> } | null;
  const fieldErrors = Object.values(problem?.errors ?? {}).flat();
  if (fieldErrors.length) return fieldErrors.join(' ');
  return problem?.detail ?? 'Une erreur est survenue.';
}
