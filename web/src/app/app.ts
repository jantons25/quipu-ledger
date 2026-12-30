import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { SesionActual } from './sesion';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (sesion.datos(); as s) {
      <header>
        <a class="marca" routerLink="/cuentas">Quipu</a>
        <nav aria-label="Principal">
          <a routerLink="/cuentas" routerLinkActive="aqui" ariaCurrentWhenActive="page">Cuentas</a>
          @if (s.rol === 'Cliente') {
            <a routerLink="/transferir" routerLinkActive="aqui" ariaCurrentWhenActive="page">Transferir</a>
          } @else {
            <a routerLink="/alertas" routerLinkActive="aqui" ariaCurrentWhenActive="page">Alertas</a>
          }
        </nav>
        <p>{{ s.nombre }}, {{ s.rol.toLowerCase() }}</p>
        <button class="segundo" type="button" (click)="salir()">Salir</button>
      </header>
    }
    <main><router-outlet /></main>
  `,
  styles: `
    header {
      display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem 1.5rem;
      padding: 0.75rem clamp(1rem, 4vw, 2.5rem); background: var(--hoja); border-bottom: 5px solid var(--tinta);
    }
    .marca { font-stretch: 125%; font-weight: 720; font-size: 1.25rem; color: var(--tinta); text-decoration: none; }
    nav { display: flex; gap: 1rem; margin-right: auto; }
    nav a { text-decoration: none; padding: 0.4rem 0; border-bottom: 3px solid transparent; }
    nav a.aqui { border-color: var(--qolle); font-weight: 600; }
    header p { color: var(--suave); }
    main { max-width: 68rem; margin: 0 auto; padding: 2rem clamp(1rem, 4vw, 2.5rem) 4rem; }
  `,
})
export class App {
  protected readonly sesion = inject(SesionActual);
  private readonly rutas = inject(Router);

  protected salir() {
    this.sesion.guardar(null);
    this.rutas.navigateByUrl('/entrar');
  }
}
