export interface Quote {
  id: string;
  reference: string;
  state: string;
  requesterId: string;
  reportingOrganizationId: string | null;
  title: string | null;
  description: string | null;
  businessJustification: string | null;
  categoryId: string | null;
  categoryFields: Record<string, unknown>;
  totalAmount: number | null;
  currencyCode: string | null;
  euroAmount: number | null;
  exchangeRateToEuro: number | null;
  exchangeRateDate: string | null;
  watcherIds: string[];
  attachmentIds: string[];
  approvalChainRoleCodes: string[];
  processDefinitionVersionId: string | null;
  authorityMatrixVersionId: string | null;
  originalQuoteReference: string | null;
  createdAt: string;
  updatedAt: string;
  submittedAt: string | null;
}

export interface QuoteDraft {
  reference: string;
  title: string | null;
  description: string | null;
  businessJustification: string | null;
  categoryId: string | null;
  totalAmount: number | null;
  currencyCode: string | null;
}

export interface ApiResponse<T> {
  success: boolean;
  data: T;
  message: string;
}
