import { HttpErrorResponse } from '@angular/common/http';

export function getApiErrorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    if (typeof error.error === 'object' && error.error !== null) {
      if ('message' in error.error && typeof error.error.message === 'string') {
        return error.error.message;
      }
      if ('error' in error.error && typeof error.error.error === 'string') {
        return error.error.error;
      }
    }

    return error.status === 0
      ? 'Could not reach the API. Check that the backend is running on port 3000.'
      : `The API request failed (${error.status}).`;
  }

  return error instanceof Error ? error.message : 'An unexpected error occurred.';
}
