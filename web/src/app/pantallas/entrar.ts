import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { Api, explicar } from '../api';
import { SesionActual } from '../sesion';

@Component({
  selector: 'app-entrar',
  imports: [FormsModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="portada">
      <img src="icono.svg" alt="" width="64" height="64" />
      <h1>Quipu, un libro contable que no se puede reescribir</h1>
      <p>Cada pago queda anotado para siempre, como los nudos en la cuerda con la que los incas llevaban sus cuentas.</p>
      <svg aria-hidden="true" viewBox="0 0 520 190">
        <path class="madre" d="M8 24 C 140 16, 340 34, 512 24" />
        @for (c of cuerdas; track c.x) {
          <g [class.oro]="c.oro">
            <path [attr.d]="'M' + c.x + ' 25 q 5 ' + c.largo / 2 + ' 0 ' + c.largo" />
            @for (n of c.nudos; track n) { <ellipse [attr.cx]="c.x + 1" [attr.cy]="25 + n" rx="7" ry="5.2" /> }
          </g>
        }
      </svg>
      <p class="firma">por ASTRA STUDIO</p>
    </div>
    <div class="acceso">
      <h2>¿Quién quieres ser?</h2>
      <p class="suave">Es una demostración con dinero inventado.</p>
      <div class="quien" role="group" aria-label="Usuarios de demostración">
        @for (u of usuarios; track u.alias) {
          <button type="button" class="segundo" [attr.aria-pressed]="alias() === u.alias" (click)="alias.set(u.alias)">
            <strong>{{ u.nombre }}</strong><span>{{ u.hace }}</span>
          </button>
        }
      </div>
      <form (ngSubmit)="entrar()">
        <label>Usuario
          <input name="alias" autocomplete="username" required maxlength="60" [(ngModel)]="alias" />
        </label>
        <label>Contraseña
          <input name="clave" type="password" autocomplete="current-password" required maxlength="200" [(ngModel)]="clave" />
        </label>
        <button [disabled]="ocupado() || !alias() || !clave()">Entrar</button>
        <p class="error" role="alert">{{ error() }}</p>
      </form>
    </div>
  `,
  styles: `
    :host { display: grid; grid-template-columns: minmax(0, 1.1fr) minmax(0, 1fr); min-height: 100dvh; }
    .portada { background: var(--noche); color: #fff; padding: clamp(1.5rem, 5vw, 4rem); display: flex; flex-direction: column; gap: 1.25rem; }
    .portada h1 { font-size: clamp(1.75rem, 1.1rem + 2.4vw, 3rem); line-height: 1.08; max-width: 14em; margin-top: auto; }
    .portada p { font-size: 1.125rem; max-width: 34em; color: #d3dae3; }
    .portada svg { width: 100%; max-width: 34rem; margin: 1rem 0 auto; }
    .portada .firma { font-size: 0.8125rem; color: #aab3cc; }
    path { fill: none; stroke: #8fa0dc; stroke-width: 3; stroke-linecap: round; }
    ellipse { fill: #8fa0dc; }
    .madre { stroke: #fff; stroke-width: 6; }
    .oro path { stroke: var(--qolle); }
    .oro ellipse { fill: var(--qolle); }
    .acceso { padding: clamp(1.5rem, 5vw, 4rem); display: grid; align-content: center; gap: 0.75rem; justify-items: start; }
    .acceso > * { width: 100%; max-width: 27rem; }
    h2 { font-size: 1.625rem; font-weight: 700; letter-spacing: -0.015em; }
    .quien { display: grid; grid-template-columns: 1fr 1fr; gap: 0.6rem; margin: 0.5rem 0; }
    .quien button { display: grid; align-content: start; justify-content: start; gap: 0.1rem; padding: 0.7rem 0.9rem; border-radius: var(--r-campo); text-align: left; font-weight: 400; line-height: 1.35; }
    .quien button[aria-pressed='true'] { background: var(--bruma); border-color: var(--anil); box-shadow: inset 0 0 0 1px var(--anil); }
    form { display: grid; gap: 1rem; }
    form button { min-height: 3.1rem; font-size: 1rem; }
    @media (max-width: 56rem) {
      :host { grid-template-columns: minmax(0, 1fr); min-height: 0; }
      .portada { gap: 0.75rem; }
      .portada svg, .portada .firma { display: none; }
      .portada img { width: 2.75rem; height: 2.75rem; }
      .portada p { font-size: 1rem; }
    }
  `,
})
export class Entrar {
  private readonly api = inject(Api);
  private readonly sesion = inject(SesionActual);
  private readonly rutas = inject(Router);

  /** Adorno: no representa ninguna cuenta. */
  protected readonly cuerdas = [
    { x: 50, largo: 96, nudos: [60, 82] },
    { x: 118, largo: 140, nudos: [126] },
    { x: 186, largo: 74, nudos: [32, 46, 60] },
    { x: 254, largo: 154, nudos: [112, 140], oro: true },
    { x: 322, largo: 88, nudos: [74] },
    { x: 390, largo: 120, nudos: [78, 92, 106] },
    { x: 458, largo: 66, nudos: [52] },
  ];
  protected readonly usuarios = [
    { alias: 'ana', nombre: 'Ana', hace: 'Clienta: transfiere' },
    { alias: 'luis', nombre: 'Luis', hace: 'Cliente: recibe' },
    { alias: 'olga', nombre: 'Olga', hace: 'Operadora: deposita y revisa alertas' },
    { alias: 'adela', nombre: 'Adela', hace: 'Auditora: comprueba el libro' },
  ];
  protected readonly alias = signal('ana');
  protected readonly clave = signal('');
  protected readonly error = signal('');
  protected readonly ocupado = signal(false);

  protected entrar() {
    this.ocupado.set(true);
    this.error.set('');
    this.api.entrar(this.alias(), this.clave()).subscribe({
      next: (s) => {
        this.sesion.guardar(s);
        this.rutas.navigateByUrl('/cuentas');
      },
      error: (e) => {
        this.error.set(explicar(e));
        this.ocupado.set(false);
      },
    });
  }
}
