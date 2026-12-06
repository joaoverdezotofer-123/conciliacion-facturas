export interface AuditLog {
  id: string;
  userId: string;
  userEmail: string;
  action: string;
  legacySystemCode?: string;
  businessUnitCode?: string;
  documentNumber?: string;
  previousStatus?: string;
  newStatus?: string;
  result: string;
  details?: string;
  ipAddress?: string;
  createdAt: string;
}
