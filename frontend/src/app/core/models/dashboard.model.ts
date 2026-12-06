import { InvoiceSummary } from './invoice.model';

export interface DashboardCounter {
  totalLegacy: number;
  extractedToStg: number;
  notExtracted: number;
  reconciled: number;
  inconsistent: number;
  error: number;
  notAvailable: number;
}

export interface DashboardCategoryCount {
  category: string;
  count: number;
}

export interface DashboardSummary {
  counters: DashboardCounter;
  topErrorCategories: DashboardCategoryCount[];
  recentErrors: InvoiceSummary[];
  conciliationRate: number;
  pendingReprocessing: number;
  criticalBusinessUnit?: string;
  lastErpSync?: Date;
  /** Primer y último día (YYYY-MM-DD) del rango que resume el dashboard. */
  dateFrom: string;
  dateTo: string;
  /** Documentos generados en los sistemas legados dentro del rango (los "procesados"). */
  generatedInLegacy: number;
  /** De los generados en el legado, los que ya existen en ERP en la nube (enviados al ERP). */
  sentToErp: number;
  /** Documentos que existen solo en el ERP: no se generaron en un legado del rango. */
  existsOnlyInErp: number;
  /** Alias antiguo de generatedInLegacy. */
  processedThisWeek: number;
}
