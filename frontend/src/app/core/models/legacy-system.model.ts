/** Sistema legado disponible para el combo "Sistema origen". */
export interface LegacySystem {
  code: string;
  displayName: string;
}

/** Unidad de negocio disponible en cascada, una vez elegido el sistema legado. */
export interface BusinessUnit {
  code: string;
  displayName: string;
  erpOrganizationName: string;
}
