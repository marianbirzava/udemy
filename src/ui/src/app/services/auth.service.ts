import { HttpClient } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { map, Observable, tap } from 'rxjs';

const API_BASE_URL = 'http://localhost:3000/api';
const TOKEN_STORAGE_KEY = 'approvalWorkflowToken';

interface LoginResponse {
  success: boolean;
  token?: string;
  error?: string;
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  readonly token = signal<string | null>(localStorage.getItem(TOKEN_STORAGE_KEY));
  readonly isAuthenticated = computed(() => this.token() !== null);

  login(username: string, password: string): Observable<void> {
    return this.http
      .post<LoginResponse>(`${API_BASE_URL}/login`, { username, password })
      .pipe(
        map((response) => {
          if (!response.success || !response.token) {
            throw new Error(response.error ?? 'Sign-in failed.');
          }

          return response.token;
        }),
        tap((token) => {
          localStorage.setItem(TOKEN_STORAGE_KEY, token);
          this.token.set(token);
        }),
        map(() => undefined),
      );
  }

  logout(): void {
    localStorage.removeItem(TOKEN_STORAGE_KEY);
    this.token.set(null);
  }
}
