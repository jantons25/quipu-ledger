import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Api, Estado, explicar } from '../api';
import { CuandoPipe, DineroPipe, limitesDelMes, mesEnLima } from '../formato';
import { Quipu } from '../quipu';
import { SesionActual } from '../sesion';

const TRAMO = 100;

@Component({
  selector: 'app-movimientos',
  imports: [FormsModule, RouterLink, Quipu, DineroPipe, CuandoPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="pantalla">
      <div class="titulo">
        <div>
          <h1>Cuenta N.º {{ id() }}, en {{ moneda() === 'PEN' ? 'soles' : 'dólares' }}</h1>
          @if (estado(); as e) {
            <p class="saldo">{{ e.saldoFinal | dinero: moneda() }}</p>
            @if (mes() !== actual) { <p class="suave">Saldo al terminar ese mes</p> }
          }
        </div>
        <div class="acciones">
          <label>Mes <input type="month" [max]="actual" [(ngModel)]="mes" /></label>
          @if (rol === 'Cliente') { <a class="boton" routerLink="/transferir">Transferir</a> }
        </div>
      </div>
      <p class="error" role="alert">{{ error() }}</p>
      @if (estado(); as e) {
        <section class="hoja" aria-label="Resumen del mes">
          <dl>
            <div><dt>Saldo al empezar</dt><dd>{{ e.saldoInicial | dinero: moneda() }}</dd></div>
            <div><dt>Entró</dt><dd class="abono">+ {{ e.totalAbonos | dinero: moneda() }}</dd></div>
            <div><dt>Salió</dt><dd class="cargo">− {{ e.totalCargos | dinero: moneda() }}</dd></div>
          </dl>
          @if (e.movimientos.length) {
            <app-quipu [estado]="e" [moneda]="moneda()" />
          } @else {
            <p>No hubo movimientos en este mes. Elige otro mes para ver su historia.</p>
          }
        </section>
        @if (e.movimientos.length) {
          <h2>Movimientos del mes</h2>
          <div class="tabla">
            <table>
              <thead><tr>
                <th scope="col">Fecha</th><th scope="col">Descripción</th>
                <th scope="col" class="numero">Monto</th><th scope="col" class="numero saldos">Saldo</th>
              </tr></thead>
              <tbody>
                @for (m of visibles(); track m.asientoId) {
                  <tr>
                    <td class="fecha suave">{{ m.fecha | cuando }}</td>
                    <td class="texto">{{ m.descripcion }}</td>
                    <td class="numero monto" [class]="m.abono ? 'abono' : 'cargo'">{{ m.abono ? '+' : '−' }} {{ m.abono + m.cargo | dinero: moneda() }}</td>
                    <td class="numero saldos">{{ m.saldo | dinero: moneda() }}</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
          @if (visibles().length < e.movimientos.length) {
            <div><button class="segundo" type="button" (click)="cuantos.set(cuantos() + 100)">
              Mostrar más ({{ e.movimientos.length - visibles().length }})</button></div>
          }
        }
      }
    </div>
  `,
  styles: `
    .titulo { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: end; gap: 1rem; }
    h1 { font-size: 1.125rem; font-weight: 500; letter-spacing: 0; color: var(--suave); }
    .saldo { font-size: clamp(2.25rem, 1.6rem + 2.4vw, 2.9rem); font-weight: 700; letter-spacing: -0.025em; line-height: 1.15; font-variant-numeric: tabular-nums; }
    .acciones { display: flex; flex-wrap: wrap; align-items: center; gap: 1rem; }
    .acciones label { display: flex; align-items: center; gap: 0.6rem; }
    section { padding: 1.4rem 1.5rem 1.25rem; display: grid; gap: 1rem; }
    dl { display: flex; flex-wrap: wrap; gap: 0.75rem 2.75rem; margin: 0; }
    dt { color: var(--suave); font-size: 0.90625rem; }
    dd { margin: 0; font-size: 1.25rem; font-weight: 600; font-variant-numeric: tabular-nums; }
    .fecha { white-space: nowrap; }
    .texto { font-weight: 500; overflow-wrap: anywhere; }
    .monto { font-weight: 600; }
    @media (max-width: 45rem) {
      .acciones .boton { display: none; } /* Ya está en la barra de abajo. */
      dl { display: grid; grid-template-columns: 1fr 1fr; }
      dl div:first-child { grid-column: 1 / -1; }
      section { padding: 1rem; }
      .saldos { display: none; }
      th, td { padding-inline: 0.4rem; }
      th:first-child, td:first-child { padding-left: 1rem; }
      .monto, th.numero:nth-child(3) { padding-right: 1rem; }
      .fecha { white-space: normal; font-size: 0.875rem; }
    }
  `,
})
export class Movimientos {
  readonly id = input.required<string>();

  private readonly api = inject(Api);
  protected readonly rol = inject(SesionActual).datos()?.rol;
  protected readonly actual = mesEnLima();
  protected readonly mes = signal(this.actual);
  protected readonly estado = signal<Estado | null>(null);
  protected readonly moneda = signal<'PEN' | 'USD'>('PEN');
  protected readonly error = signal('');
  protected readonly cuantos = signal(TRAMO);
  /** Lo más reciente primero. */
  protected readonly visibles = computed(() => this.estado()?.movimientos.slice().reverse().slice(0, this.cuantos()) ?? []);

  constructor() {
    effect((alCambiar) => {
      const pedido = this.api.cuenta(Number(this.id())).subscribe({ next: (c) => this.moneda.set(c.moneda), error: () => {} });
      alCambiar(() => pedido.unsubscribe());
    });
    effect((alCambiar) => {
      if (!this.mes()) return;
      const { desde, hasta } = limitesDelMes(this.mes());
      const pedido = this.api.estado(Number(this.id()), desde, hasta).subscribe({
        next: (e) => { this.error.set(''); this.cuantos.set(TRAMO); this.estado.set(e); },
        error: (e) => { this.estado.set(null); this.error.set(explicar(e)); },
      });
      alCambiar(() => pedido.unsubscribe()); // Si cambia de mes antes de que responda, esa respuesta ya no importa.
    });
  }
}
