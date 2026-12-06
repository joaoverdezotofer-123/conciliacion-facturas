import { AreaDerivation } from './invoice.model';

/** Factura con error de integración en la bandeja de derivación, ya clasificada por el ML. */
export interface DerivationQueueItem {
  legacySystemCode: string;
  businessUnitCode: string;
  businessUnitName: string;
  documentNumber: string;
  transactionType: string;
  transactionDate: string;
  customerName: string;
  legacyAmount: number;
  errorMessage: string;
  predictionAvailable: boolean;
  predictedCategory?: string;
  confidence: number;
  needsManualReview: boolean;
  modelVersion?: string;
  suggestedAreaName?: string;
  derivation?: AreaDerivation | null;
}

export interface AreaCount {
  areaName: string;
  count: number;
}

export interface DerivationQueueSummary {
  totalErrors: number;
  pending: number;
  confirmed: number;
  reassigned: number;
  acceptanceRate?: number | null;
  byArea: AreaCount[];
}

export interface DerivationQueue {
  items: DerivationQueueItem[];
  summary: DerivationQueueSummary;
}

export interface DerivationQueueFilter {
  legacySystemCode: string;
  businessUnitCode: string;
  dateFrom: string;
  dateTo: string;
}

/** Una decisión de la confirmación/reasignación en lote. */
export interface BulkAreaDerivationItem {
  legacySystemCode: string;
  businessUnitCode: string;
  documentNumber: string;
  predictedCategory?: string;
  confidence?: number;
  modelVersion?: string;
  suggestedAreaName: string;
  finalAreaName: string;
  comment?: string;
}

export interface BulkAreaDerivationResult {
  legacySystemCode: string;
  businessUnitCode: string;
  documentNumber: string;
  derivation: AreaDerivation;
}
