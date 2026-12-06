import { Injectable, signal } from '@angular/core';

/**
 * Estado puramente de presentación (Fase 1.4 — responsive) para el menú lateral en pantallas
 * angostas (tablet/móvil). No participa en ninguna regla de negocio; solo coordina header/sidebar.
 */
@Injectable({ providedIn: 'root' })
export class LayoutUiService {
  private readonly sidebarOpenState = signal(false);
  readonly sidebarOpen = this.sidebarOpenState.asReadonly();

  toggleSidebar(): void {
    this.sidebarOpenState.update(open => !open);
  }

  closeSidebar(): void {
    this.sidebarOpenState.set(false);
  }
}
