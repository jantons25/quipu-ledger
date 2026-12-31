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
        <a class="marca" routerLink="/cuentas"><img src="icono.svg" alt="" width="40" height="40" /> Quipu</a>
        <nav aria-label="Principal">
          <a routerLink="/cuentas" routerLinkActive="aqui" ariaCurrentWhenActive="page">
            <svg aria-hidden="true" viewBox="0 0 20 20"><path d="M3 5h14v11H3zM3 9h14M6 13h3" /></svg>Cuentas</a>
          @if (s.rol === 'Cliente') {
            <a routerLink="/transferir" routerLinkActive="aqui" ariaCurrentWhenActive="page">
              <svg aria-hidden="true" viewBox="0 0 20 20"><path d="M3 7h13l-3-3M17 13H4l3 3" /></svg>Transferir</a>
          } @else {
            <a routerLink="/alertas" routerLinkActive="aqui" ariaCurrentWhenActive="page">
              <svg aria-hidden="true" viewBox="0 0 20 20"><path d="M10 3l8 14H2zM10 8v4M10 14.4v.2" /></svg>Alertas</a>
          }
        </nav>
        <div class="quien">
          <span class="inicial" aria-hidden="true">{{ s.nombre[0] }}</span>
          <p><strong>{{ s.nombre }}</strong>{{ s.rol }}</p>
          <button type="button" aria-label="Salir" title="Salir" (click)="salir()">
            <svg aria-hidden="true" viewBox="0 0 20 20"><path d="M8 4H4v12h4M8 10h9l-3-3M17 10l-3 3" /></svg>
          </button>
        </div>
        <p class="firma">por ASTRA STUDIO</p>
      </header>
    }
    <main [class.fuera]="!sesion.datos()"><router-outlet /></main>
  `,
  styles: `
    :host { display: flex; min-height: 100dvh; }
    header {
      --foco: var(--qolle);
      flex: 0 0 14.5rem; height: 100dvh; position: sticky; top: 0; display: flex; flex-direction: column; gap: 1.5rem;
      padding: 1.4rem 0.875rem 1.1rem; background: var(--noche); color: #fff;
    }
    .marca { display: flex; align-items: center; gap: 0.75rem; padding: 0 0.4rem; font-size: 1.3rem; font-weight: 700; color: #fff; text-decoration: none; }
    nav { display: grid; gap: 0.25rem; margin-bottom: auto; }
    nav a {
      display: flex; align-items: center; gap: 0.75rem; min-height: 2.75rem; padding: 0 0.875rem; border-radius: var(--r-campo);
      color: #d3dae3; font-weight: 500; text-decoration: none;
    }
    nav a:hover { background: rgb(255 255 255 / 0.08); }
    nav a.aqui { background: var(--anil); color: #fff; font-weight: 600; }
    svg { width: 1.25rem; height: 1.25rem; flex: none; fill: none; stroke: currentColor; stroke-width: 1.7; stroke-linecap: round; stroke-linejoin: round; }
    .quien { display: flex; align-items: center; gap: 0.75rem; padding: 1rem 0.4rem 0; border-top: 1px solid rgb(255 255 255 / 0.18); }
    .quien p { flex: 1; font-size: 0.90625rem; line-height: 1.35; color: #c3ccd6; }
    .quien strong { display: block; font-weight: 600; color: #fff; }
    .quien button { background: transparent; color: #d3dae3; padding: 0; width: 2.75rem; border-radius: var(--r-campo); }
    .quien button:hover { background: rgb(255 255 255 / 0.08); }
    .inicial { display: grid; place-items: center; width: 2.4rem; height: 2.4rem; border-radius: 999px; background: var(--anil); font-weight: 600; }
    .firma { padding: 0 0.4rem; margin-top: -0.75rem; font-size: 0.8125rem; color: #aab3cc; }
    main { flex: 1; min-width: 0; max-width: 80rem; padding: 2rem clamp(1rem, 3vw, 2.5rem) 3rem; }
    main.fuera { max-width: none; padding: 0; }
    @media (max-width: 56rem) {
      :host { display: block; }
      header { position: static; height: auto; flex-direction: row; align-items: center; padding: 0.75rem 1rem; }
      .marca { margin-right: auto; padding: 0; }
      .marca img { width: 2.1rem; height: 2.1rem; }
      .quien { padding: 0; border: 0; }
      .inicial, .firma { display: none; }
      nav {
        position: fixed; z-index: 1; inset: auto 0 0; margin: 0; grid-auto-flow: column; grid-auto-columns: 1fr;
        padding: 0.5rem 0.75rem calc(0.5rem + env(safe-area-inset-bottom)); background: var(--noche);
      }
      nav a { flex-direction: column; justify-content: center; gap: 0.15rem; min-height: 3.25rem; font-size: 0.84375rem; font-weight: 600; }
      main { padding: 1.25rem 1rem 6.5rem; }
    }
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
