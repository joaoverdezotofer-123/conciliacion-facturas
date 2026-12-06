import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { HeaderComponent } from '../header/header.component';
import { SidebarComponent } from '../sidebar/sidebar.component';
import { FooterComponent } from '../footer/footer.component';

@Component({
  selector: 'app-main-layout',
  standalone: true,
  imports: [RouterOutlet, HeaderComponent, SidebarComponent, FooterComponent],
  template: `
    <div class="layout">
      <app-header />
      <div class="layout__body">
        <app-sidebar />
        <main class="layout__content">
          <router-outlet />
        </main>
      </div>
      <app-footer />
    </div>
  `,
  styles: [`
    .layout { display: flex; flex-direction: column; height: 100vh; }
    .layout__body { display: flex; flex: 1; min-height: 0; }
    .layout__content { flex: 1; overflow-y: auto; padding: 1.75rem 2rem; background: var(--color-bg); }

    @media (max-width: 900px) {
      .layout__content { padding: 1.25rem 1rem; }
    }
    @media (max-width: 480px) {
      .layout__content { padding: 1rem 0.75rem; }
    }
  `]
})
export class MainLayoutComponent {}
