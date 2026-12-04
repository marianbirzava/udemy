import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { Quote, QuoteDraft } from '../../models/quote';
import { getApiErrorMessage } from '../../services/api-error';
import { QuoteService } from '../../services/quote.service';
import { QuoteFormComponent } from '../quote-form/quote-form.component';

@Component({
  selector: 'approval-quotes',
  imports: [DatePipe, DecimalPipe, QuoteFormComponent],
  templateUrl: './quotes.component.html',
  styleUrl: './quotes.component.css',
})
export class QuotesComponent {
  private readonly quoteService = inject(QuoteService);
  readonly quotes = signal<Quote[]>([]);
  readonly loading = signal(true);
  readonly saving = signal(false);
  readonly editorOpen = signal(false);
  readonly editingQuote = signal<Quote | null>(null);
  readonly errorMessage = signal('');
  readonly statusMessage = signal('');
  readonly draftCount = computed(
    () => this.quotes().filter((quote) => quote.state === 'Draft').length,
  );
  readonly pendingCount = computed(
    () =>
      this.quotes().filter((quote) =>
        ['InReview', 'AwaitingApprover'].includes(quote.state),
      ).length,
  );

  constructor() {
    this.loadQuotes();
  }

  openCreate(): void {
    this.errorMessage.set('');
    this.statusMessage.set('');
    this.editingQuote.set(null);
    this.editorOpen.set(true);
  }

  openEdit(quote: Quote): void {
    this.errorMessage.set('');
    this.statusMessage.set('');
    this.editingQuote.set(quote);
    this.editorOpen.set(true);
  }

  closeEditor(): void {
    if (this.saving()) {
      return;
    }
    this.editorOpen.set(false);
    this.editingQuote.set(null);
  }

  saveQuote(draft: QuoteDraft): void {
    this.saving.set(true);
    this.errorMessage.set('');
    const editing = this.editingQuote();
    const request = editing
      ? this.quoteService.updateQuote(editing.id, { ...editing, ...draft })
      : this.quoteService.createQuote(draft);

    request.subscribe({
      next: (savedQuote) => {
        this.saving.set(false);
        this.quotes.set(
          editing
            ? this.quotes().map((quote) => (quote.id === savedQuote.id ? savedQuote : quote))
            : [savedQuote, ...this.quotes()],
        );
        this.editorOpen.set(false);
        this.editingQuote.set(null);
        this.statusMessage.set(editing ? 'Quote updated.' : 'Quote created.');
      },
      error: (error: unknown) => {
        this.saving.set(false);
        this.errorMessage.set(getApiErrorMessage(error));
      },
    });
  }

  deleteQuote(quote: Quote): void {
    const confirmed = globalThis.confirm(`Delete quote ${quote.reference}? This cannot be undone.`);
    if (!confirmed) {
      return;
    }

    this.errorMessage.set('');
    this.statusMessage.set('');
    this.quoteService.deleteQuote(quote.id).subscribe({
      next: () => {
        this.quotes.set(this.quotes().filter((item) => item.id !== quote.id));
        this.statusMessage.set(`Quote ${quote.reference} deleted.`);
      },
      error: (error: unknown) => {
        this.errorMessage.set(getApiErrorMessage(error));
      },
    });
  }

  stateClass(state: string): string {
    return `state state--${state.toLowerCase()}`;
  }

  private loadQuotes(): void {
    this.loading.set(true);
    this.errorMessage.set('');
    this.quoteService.getQuotes().subscribe({
      next: (quotes) => {
        this.quotes.set(quotes);
        this.loading.set(false);
      },
      error: (error: unknown) => {
        this.loading.set(false);
        this.errorMessage.set(getApiErrorMessage(error));
      },
    });
  }
}
