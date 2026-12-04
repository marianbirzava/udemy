import { HttpClient, HttpHeaders } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { ApiResponse, Quote, QuoteDraft } from '../models/quote';
import { AuthService } from './auth.service';

const API_BASE_URL = 'http://localhost:3000/api/quotes';

@Injectable({ providedIn: 'root' })
export class QuoteService {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);

  getQuotes(): Observable<Quote[]> {
    return this.http
      .get<ApiResponse<Quote[]>>(API_BASE_URL, { headers: this.authHeaders() })
      .pipe(map((response) => response.data));
  }

  createQuote(draft: QuoteDraft): Observable<Quote> {
    return this.http
      .post<ApiResponse<Quote>>(API_BASE_URL, draft, { headers: this.authHeaders() })
      .pipe(map((response) => response.data));
  }

  updateQuote(id: string, quote: Quote): Observable<Quote> {
    return this.http
      .put<ApiResponse<Quote>>(`${API_BASE_URL}/${id}`, quote, {
        headers: this.authHeaders(),
      })
      .pipe(map((response) => response.data));
  }

  deleteQuote(id: string): Observable<void> {
    return this.http
      .delete<{ success: boolean }>(`${API_BASE_URL}/${id}`, {
        headers: this.authHeaders(),
      })
      .pipe(map(() => undefined));
  }

  private authHeaders(): HttpHeaders {
    const token = this.auth.token();
    if (!token) {
      throw new Error('Sign in before managing quotes.');
    }

    return new HttpHeaders({ Authorization: `Bearer ${token}` });
  }
}
