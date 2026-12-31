import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Api, Cuenta, Transferencia, explicar, seCortoLaRed } from '../api';
import { DineroPipe } from '../formato';

@Component({
  selector: 'app-transferir',
  imports: [FormsModule, RouterLink, DineroPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="pantalla">
      <h1>Transferir</h1>
      @if (hecha(); as t) {
        <section class="hecha hoja" role="status">
          <svg aria-hidden="true" viewBox="0 0 40 40"><circle cx="20" cy="20" r="20" /><path d="M12 20.5l5.5 5.5L28.5 15" /></svg>
          <h2>Enviaste {{ t.monto | dinero: moneda() }} a la cuenta N.º {{ t.destinoId }}</h2>
          <dl class="ficha">
            <div><dt>Salió de</dt><dd>Cuenta N.º {{ t.origenId }}</dd></div>
            <div><dt>Descripción</dt><dd>{{ t.descripcion }}</dd></div>
            <div><dt>Registro</dt><dd>N.º {{ t.id }}</dd></div>
          </dl>
          <p><a [routerLink]="['/cuentas', t.origenId]">Ver los movimientos de tu cuenta</a></p>
          <div><button type="button" (click)="otra()">Hacer otra transferencia</button></div>
        </section>
      } @else {
        <div class="partes hoja">
          <form #f="ngForm" (ngSubmit)="enviar()">
            <h2>Datos del pago</h2>
            <label>Desde tu cuenta
              <select name="origen" required [disabled]="dudosa()" [(ngModel)]="origen">
                @for (c of cuentas(); track c.id) {
                  <option [ngValue]="c.id">N.º {{ c.id }}, saldo {{ c.saldo | dinero: c.moneda }}</option>
                }
              </select>
            </label>
            <label>Número de la cuenta que recibe
              <input name="destino" type="number" min="1" step="1" required inputmode="numeric" [disabled]="dudosa()" [(ngModel)]="destino" />
            </label>
            <label>Monto
              <input name="monto" type="number" min="0.01" max="1000000000" step="0.01" required inputmode="decimal" [disabled]="dudosa()" [(ngModel)]="monto" />
            </label>
            <label>Descripción
              <input name="descripcion" required maxlength="200" [disabled]="dudosa()" [(ngModel)]="descripcion" />
            </label>
            @if (dudosa()) {
              <p role="alert">Se cortó la conexión y no sabemos si el pago llegó. Vuelve a intentarlo sin miedo:
                si ya se hizo, no se cobrará otra vez.</p>
              <button>Volver a intentar el mismo pago</button>
            } @else {
              <button [disabled]="ocupado() || !completo()">Transferir</button>
            }
            <p class="error" role="alert">{{ error() }}</p>
          </form>
          <section class="resumen" aria-labelledby="t-resumen">
            <h2 id="t-resumen">Resumen</h2>
            <p class="monto">Vas a enviar <strong>{{ monto() ?? 0 | dinero: moneda() }}</strong></p>
            <svg aria-hidden="true" viewBox="0 0 360 112">
              <path d="M24 24 C 40 110, 320 110, 336 24" /><circle cx="24" cy="24" r="9" /><circle cx="336" cy="24" r="9" />
              @if (completo()) { <ellipse cx="180" cy="88" rx="17" ry="12" /> }
            </svg>
            <dl class="ficha">
              <div><dt>Sale de</dt><dd>{{ origen() ? 'Cuenta N.º ' + origen() : 'Elige una cuenta' }}</dd></div>
              <div><dt>Recibe</dt><dd>{{ destino() ? 'Cuenta N.º ' + destino() : 'Falta el número' }}</dd></div>
              @if (queda() !== null) {
                @if (queda()! < 0) {
                  <div><dt>Te faltan</dt><dd>{{ -queda()! | dinero: moneda() }}</dd></div>
                } @else {
                  <div><dt>Te quedará</dt><dd>{{ queda()! | dinero: moneda() }}</dd></div>
                }
              }
            </dl>
          </section>
        </div>
        <section class="caja nota" aria-labelledby="t-corte">
          <header><h2 id="t-corte">Si se corta la conexión</h2></header>
          <p class="cuerpo">Vuelve a intentarlo sin miedo: el mismo pago no se cobra dos veces.</p>
        </section>
      }
    </div>
  `,
  styles: `
    .partes { display: grid; grid-template-columns: minmax(0, 1.1fr) minmax(0, 1fr); max-width: 65rem; overflow: hidden; }
    form { display: grid; gap: 1.25rem; align-content: start; padding: clamp(1.1rem, 3vw, 2rem); }
    form button { justify-self: start; min-height: 3.1rem; padding-inline: 2rem; font-size: 1rem; }
    .resumen { background: var(--anil); color: #fff; padding: clamp(1.1rem, 3vw, 2rem); display: grid; align-content: start; gap: 1.1rem; }
    .resumen strong { font-weight: 600; font-variant-numeric: tabular-nums; }
    .monto { text-align: center; }
    .monto strong { display: block; font-size: clamp(2rem, 1.4rem + 2.2vw, 3rem); font-weight: 700; letter-spacing: -0.025em; line-height: 1.2; overflow-wrap: anywhere; }
    .resumen path { fill: none; stroke: #fff; stroke-width: 4; stroke-linecap: round; }
    .resumen circle { fill: #fff; }
    .resumen ellipse { fill: var(--qolle); }
    .resumen .ficha > div { border-color: rgb(255 255 255 / 0.3); }
    .resumen dt { color: #dfe5f7; }
    .resumen dd { text-align: right; font-variant-numeric: tabular-nums; }
    form h2, .resumen h2 { font-size: 1.0625rem; }
    .nota { max-width: 65rem; }
    .hecha { display: grid; gap: 0.75rem; padding: clamp(1.25rem, 3vw, 2rem); max-width: 40rem; }
    .hecha svg { width: 2.75rem; }
    .hecha circle { fill: var(--chilca); }
    .hecha path { fill: none; stroke: #fff; stroke-width: 3.4; stroke-linecap: round; stroke-linejoin: round; }
    @media (max-width: 56rem) { .partes { grid-template-columns: minmax(0, 1fr); } .resumen { order: -1; } .resumen svg { display: none; } }
  `,
})
export class Transferir {
  private readonly api = inject(Api);
  /** Una clave por pago. Solo cambia cuando el pago termina o el servidor lo rechaza. */
  private clave = crypto.randomUUID();

  protected readonly cuentas = signal<Cuenta[]>([]);
  protected readonly origen = signal<number | null>(null);
  protected readonly destino = signal<number | null>(null);
  protected readonly monto = signal<number | null>(null);
  protected readonly descripcion = signal('');
  protected readonly completo = computed(
    () => !!this.origen() && !!this.destino() && (this.monto() ?? 0) > 0 && !!this.descripcion().trim(),
  );
  private readonly cuenta = computed(() => this.cuentas().find((c) => c.id === this.origen()));
  protected readonly moneda = computed(() => this.cuenta()?.moneda ?? 'PEN');
  /** Solo orienta: quien aprueba o rechaza el pago es el servidor. */
  protected readonly queda = computed(() => {
    const c = this.cuenta();
    return c ? Math.round((c.saldo - (this.monto() ?? 0)) * 100) / 100 : null;
  });
  protected readonly hecha = signal<Transferencia | null>(null);
  protected readonly dudosa = signal(false);
  protected readonly ocupado = signal(false);
  protected readonly error = signal('');

  constructor() {
    this.cargar();
  }

  private cargar() {
    this.api.cuentas().subscribe({
      next: (c) => {
        this.cuentas.set(c);
        this.origen.update((o) => o ?? c.find((x) => x.saldo > 0)?.id ?? c[0]?.id ?? null);
        if (!c.length) this.error.set('Abre una cuenta antes de transferir.');
      },
      error: (e) => this.error.set(explicar(e)),
    });
  }

  protected enviar() {
    if (this.ocupado() || !this.completo()) return;
    this.ocupado.set(true);
    this.error.set('');
    const pedido = {
      origenId: this.origen()!, destinoId: this.destino()!, monto: this.monto()!, descripcion: this.descripcion().trim(),
    };
    this.api.transferir(pedido, this.clave).subscribe({
      next: (t) => {
        this.ocupado.set(false);
        this.dudosa.set(false);
        this.clave = crypto.randomUUID();
        this.hecha.set(t);
      },
      error: (e) => {
        this.ocupado.set(false);
        this.dudosa.set(seCortoLaRed(e));
        if (!this.dudosa()) {
          this.clave = crypto.randomUUID();
          this.error.set(explicar(e));
        }
      },
    });
  }

  protected otra() {
    this.hecha.set(null);
    this.monto.set(null);
    this.descripcion.set('');
    this.cargar();
  }
}
