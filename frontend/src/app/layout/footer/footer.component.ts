import { Component } from '@angular/core';

@Component({
  selector: 'app-footer',
  standalone: true,
  template: `
    <footer class="app-footer">
      &copy; {{ year }} — Plataforma de Trazabilidad CxC (uso interno)
    </footer>
  `,
  styles: [`
    .app-footer {
      padding: 0.65rem 1.5rem;
      font-size: 0.75rem;
      color: var(--color-text-subtle);
      border-top: 1px solid var(--color-border);
      background: var(--color-surface);
    }
  `]
})
export class FooterComponent {
  protected readonly year = new Date().getFullYear();
}
