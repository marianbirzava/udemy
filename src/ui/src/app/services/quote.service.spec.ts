import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AuthService } from './auth.service';
import { Quote, QuoteDraft } from '../models/quote';
import { QuoteService } from './quote.service';

const API_URL = 'http://localhost:3000/api/quotes';
const demoToken = 'test-token';

describe('QuoteService', () => {
  let service: QuoteService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        QuoteService,
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: { token: () => demoToken } },
      ],
    });
    service = TestBed.inject(QuoteService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('loads quote records using the authenticated API and unwraps the response', () => {
    let result: Quote[] | undefined;
    service.getQuotes().subscribe((quotes) => (result = quotes));

    const request = http.expectOne(API_URL);
    expect(request.request.method).toBe('GET');
    expect(request.request.headers.get('Authorization')).toBe(`Bearer ${demoToken}`);
    request.flush({ success: true, data: [makeQuote()], message: 'Quotes retrieved' });

    expect(result?.[0].reference).toBe('Q-100');
  });

  it('creates quotes with the API contract and bearer token', () => {
    const draft: QuoteDraft = {
      reference: 'Q-101',
      title: 'Office equipment',
      description: null,
      businessJustification: null,
      categoryId: null,
      totalAmount: 125,
      currencyCode: 'EUR',
    };
    let result: Quote | undefined;
    service.createQuote(draft).subscribe((quote) => (result = quote));

    const request = http.expectOne(API_URL);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(draft);
    expect(request.request.headers.get('Authorization')).toBe(`Bearer ${demoToken}`);
    request.flush({ success: true, data: { ...makeQuote(), ...draft }, message: 'Created' });

    expect(result?.reference).toBe('Q-101');
  });

  it('updates and deletes a quote through its id route', () => {
    const quote = makeQuote();
    service.updateQuote(quote.id, quote).subscribe();

    const updateRequest = http.expectOne(`${API_URL}/${quote.id}`);
    expect(updateRequest.request.method).toBe('PUT');
    expect(updateRequest.request.headers.get('Authorization')).toBe(`Bearer ${demoToken}`);
    updateRequest.flush({ success: true, data: quote, message: 'Updated' });

    let deleted = false;
    service.deleteQuote(quote.id).subscribe(() => (deleted = true));
    const deleteRequest = http.expectOne(`${API_URL}/${quote.id}`);
    expect(deleteRequest.request.method).toBe('DELETE');
    expect(deleteRequest.request.headers.get('Authorization')).toBe(`Bearer ${demoToken}`);
    deleteRequest.flush({ success: true, message: 'Deleted' });
    expect(deleted).toBe(true);
  });
});

function makeQuote(): Quote {
  return {
    id: 'quote-100',
    reference: 'Q-100',
    state: 'Draft',
    requesterId: 'user',
    reportingOrganizationId: null,
    title: 'Office equipment',
    description: null,
    businessJustification: null,
    categoryId: null,
    categoryFields: {},
    totalAmount: 100,
    currencyCode: 'EUR',
    euroAmount: null,
    exchangeRateToEuro: null,
    exchangeRateDate: null,
    watcherIds: [],
    attachmentIds: [],
    approvalChainRoleCodes: [],
    processDefinitionVersionId: null,
    authorityMatrixVersionId: null,
    originalQuoteReference: null,
    createdAt: '2026-12-03T08:00:00Z',
    updatedAt: '2026-12-03T08:00:00Z',
    submittedAt: null,
  };
}
