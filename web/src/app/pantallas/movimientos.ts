import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api, Estado, explicar } from '../api';
import { CuandoPipe, DineroPipe, limitesDelMes, mesEnLima } from '../formato';
import { Quipu } from '../quipu';

const TRAMO = 100;

@Component({
  selector: 'app-movimientos',
  imports: [FormsModule, Quipu, DineroPipe, CuandoPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="pantalla">
      <div class="titulo">
        <h1>Cuenta N.º {{ id() }}</h1>
        <label>Mes <input type="month" [max]="actual" [(ngModel)]="mes" /></label>
      </div>
      <p class="error" role="alert">{{ error() }}</p>
      @if (estado(); as e) {
        <dl>
          <div><dt>Saldo al empezar</dt><dd>{{ e.saldoInicial | dinero: moneda() }}</dd></div>
          <div><dt>Entró</dt><dd class="abono">{{ e.totalAbonos | dinero: moneda() }}</dd></div>
          <div><dt>Salió</dt><dd class="cargo">{{ e.totalCargos | dinero: moneda() }}</dd></div>
          <div><dt>Saldo al terminar</dt><dd>{{ e.saldoFinal | dinero: moneda() }}</dd></div>
        </dl>
        @if (e.movimientos.length) {
          <app-quipu [estado]="e" [moneda]="moneda()" />
          <div class="tabla">
            <table>
              <thead><tr>
                <th scope="col">Fecha</th><th scope="col">Descripción</th>
                <th scope="col" class="numero">Monto</th><th scope="col" class="numero">Saldo</th>
              </tr></thead>
              <tbody>
                @for (m of visibles(); track m.asientoId) {
                  <tr>
                    <td class="numero fecha">{{ m.fecha | cuando }}</td>
                    <td>{{ m.descripcion }}</td>
                    <td class="numero" [class]="m.abono ? 'abono' : 'cargo'">{{ m.abono ? '+' : '−' }} {{ m.abono + m.cargo | dinero: moneda() }}</td>
                    <td class="numero">{{ m.saldo | dinero: moneda() }}</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
          @if (visibles().length < e.movimientos.length) {
            <div><button class="segundo" type="button" (click)="cuantos.set(cuantos() + 100)">
              Mostrar más ({{ e.movimientos.length - visibles().length }})</button></div>
          }
        } @else {
          <p>No hubo movimientos en este mes. Elige otro mes para ver su historia.</p>
        }
      }
    </div>
  `,
  styles: `
    .titulo { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: end; gap: 1rem; }
    dl { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 1rem; margin: 0; }
    @media (max-width: 45rem) { dl { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
    dt { color: var(--suave); }
    dd { margin: 0; font-size: 1.25rem; font-weight: 600; font-variant-numeric: tabular-nums; }
    .fecha { text-align: left; }
  `,
})
export class Movimientos {
  readonly id = input.required<string>();

  private readonly api = inject(Api);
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
