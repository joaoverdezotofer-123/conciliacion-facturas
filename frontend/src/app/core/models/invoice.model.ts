/** Estado final calculado de una factura (siempre calculado por el backend). */
export type InvoiceFinalStatus = 'Reconciled' | 'Inconsistent' | 'Error' | 'NotAvailable' | 'NotExtracted';

/** Estado individual de una etapa dentro de la trazabilidad (Legado, STG, Error BI, ERP). */
export type StageStatus = 'Ok' | 'Error' | 'Pending' | 'NotFound';

/** Severidad de una regla de diagnóstico. */
export type ErrorSeverity = 'Low' | 'Medium' | 'High' | 'Critical';

/** Etiquetas legibles para el estado final, tal como deben mostrarse en el frontend. */
export const INVOICE_FINAL_STATUS_LABELS: Record<InvoiceFinalStatus, string> = {
  Reconciled: 'Conciliada',
  Inconsistent: 'Inconsistente',
  Error: 'Error',
  NotAvailable: 'N/D',
  NotExtracted: 'No extraída'
};

/** Fila resumen de la tabla principal de facturas. */
export interface InvoiceSummary {
  legacySystemCode: string;
  businessUnitCode: string;
  businessUnitName: string;
  documentNumber: string;
  transactionType: string;
  customerIdentification: string;
  customerName: string;
  transactionDate: string;
  legacyAmount: number;

  isExtractedToStg: boolean;
  stgStatusRaw?: string;

  existsInErp: boolean;
  erpTransactionNumber?: string;
  erpAmount?: number;

  finalStatus: InvoiceFinalStatus;
  hasError: boolean;
  errorMessage?: string;
  canReprocess: boolean;
}

/** Filtro de búsqueda de facturas. Sistema origen, unidad de negocio y rango de fechas son obligatorios. */
export interface InvoiceSearchFilter {
  legacySystemCode: string;
  businessUnitCode: string;
  dateFrom: string;
  dateTo: string;
  documentNumber?: string;
  customerIdentification?: string;
  status?: InvoiceFinalStatus | '';
  page?: number;
  pageSize?: number;
}

export interface PagedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

export interface InvoiceStage {
  found: boolean;
  status: StageStatus;
  date?: string;
  identifier?: string;
  message?: string;
  additionalData?: Record<string, string>;
}

export interface InvoiceTrace {
  legacySystemCode: string;
  businessUnitCode: string;
  documentNumber: string;
  legacy: InvoiceStage;
  stg: InvoiceStage;
  error: InvoiceStage;
  erp: InvoiceStage;
  /** Nulo cuando existe en ERP: el estado definitivo se resuelve mediante /reconciliation. */
  finalStatus: InvoiceFinalStatus | null;
  failureStage?: string;
}

export interface ReconciliationField {
  field: string;
  legacyValue: string | null;
  erpValue: string | null;
  match: boolean;
  /** Aclaración opcional (p. ej. nota de crédito con signo contrario en el ERP). */
  note?: string | null;
}

export interface ReconciliationResult {
  legacySystemCode: string;
  businessUnitCode: string;
  documentNumber: string;
  isReconciled: boolean;
  status: InvoiceFinalStatus;
  legacyData: Record<string, string>;
  erpData: Record<string, string> | null;
  differences: ReconciliationField[];
}

export interface ErrorCategoryArea {
  categoryCode: string;
  areaName: string;
  description?: string;
  responsibleRole?: string;
  escalationContact?: string;
  estimatedResolutionTime?: string;
}

export interface DiagnosticResult {
  originalError: string;
  hasMatch: boolean;
  category: string;
  description: string;
  probableCause: string;
  recommendedAction: string;
  severity: ErrorSeverity;
  allowsReprocessing: boolean;
  matchedRule?: string;
  suggestedArea?: ErrorCategoryArea;
}

export interface TopCategoryPrediction {
  category: string;
  confidence: number;
}

export interface IntelligentErrorPrediction {
  isAvailable: boolean;
  predictedCategory?: string;
  confidence: number;
  needsManualReview: boolean;
  modelVersion?: string;
  topPredictions: TopCategoryPrediction[];
  warning?: string;
  reason?: string;
  suggestedArea?: ErrorCategoryArea;
}

export interface IntelligentDiagnosticFeedback {
  modelVersion?: string;
  predictedCategory?: string;
  confidence: number;
  wasCorrect: boolean;
  correctedCategory?: string;
}

/** Área institucional disponible para derivar un error de integración. */
export interface AreaOption {
  areaName: string;
  responsibleRole?: string;
  escalationContact?: string;
  estimatedResolutionTime?: string;
}

/** Solicitud para confirmar o reasignar el área sugerida por el modelo ML. */
export interface AreaDerivationRequest {
  predictedCategory?: string;
  confidence?: number;
  modelVersion?: string;
  suggestedAreaName: string;
  finalAreaName: string;
  comment?: string;
}

/** Decisión de derivación vigente de una factura (human-in-the-loop). */
export interface AreaDerivation {
  predictedCategory?: string;
  suggestedAreaName: string;
  finalAreaName: string;
  wasAccepted: boolean;
  comment?: string;
  decidedByEmail: string;
  decidedAtUtc: string;
}
