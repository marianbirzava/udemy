import {
  Component,
  EventEmitter,
  Input,
  OnChanges,
  Output,
  SimpleChanges,
} from '@angular/core';
import {
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { Quote, QuoteDraft } from '../../models/quote';

@Component({
  selector: 'approval-quote-form',
  imports: [ReactiveFormsModule],
  templateUrl: './quote-form.component.html',
  styleUrl: './quote-form.component.css',
})
export class QuoteFormComponent implements OnChanges {
  @Input() quote: Quote | null = null;
  @Input() saving = false;
  @Input() errorMessage = '';
  @Output() saveQuote = new EventEmitter<QuoteDraft>();
  @Output() cancel = new EventEmitter<void>();

  readonly form = new FormGroup({
    reference: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required],
    }),
    title: new FormControl('', { nonNullable: true }),
    categoryId: new FormControl('', { nonNullable: true }),
    totalAmount: new FormControl<number | null>(null, [Validators.min(0)]),
    currencyCode: new FormControl('EUR', { nonNullable: true }),
    description: new FormControl('', { nonNullable: true }),
    businessJustification: new FormControl('', { nonNullable: true }),
  });

  ngOnChanges(changes: SimpleChanges): void {
    if (!changes['quote']) {
      return;
    }

    this.form.reset({
      reference: this.quote?.reference ?? '',
      title: this.quote?.title ?? '',
      categoryId: this.quote?.categoryId ?? '',
      totalAmount: this.quote?.totalAmount ?? null,
      currencyCode: this.quote?.currencyCode ?? 'EUR',
      description: this.quote?.description ?? '',
      businessJustification: this.quote?.businessJustification ?? '',
    });
  }

  submit(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    const reference = value.reference.trim();
    if (!reference) {
      this.form.controls.reference.setErrors({ required: true });
      return;
    }

    const currencyCode = value.currencyCode.trim().toUpperCase();
    this.saveQuote.emit({
      reference,
      title: value.title.trim() || null,
      description: value.description.trim() || null,
      businessJustification: value.businessJustification.trim() || null,
      categoryId: value.categoryId.trim() || null,
      totalAmount: value.totalAmount,
      currencyCode: currencyCode || null,
    });
  }
}
