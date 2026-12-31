import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Api, Cuadre, Cuenta, Moneda, explicar } from '../api';
import { DineroPipe, dinero } from '../formato';
import { SesionActual } from '../sesion';

@Component({
  selector: 'app-cuentas',
  imports: [FormsModule, RouterLink, DineroPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="pantalla">
      <h1>Cuentas</h1>

      @if (rol === 'Auditor') {
        <section class="caja" aria-labelledby="t-libro">
          <header><h2 id="t-libro">Revisión del libro</h2></header>
          <div class="cuerpo revision">
            <button type="button" [disabled]="ocupado()" (click)="comprobar()">Comprobar el libro</button>
            @if (cuadre(); as c) {
              @if (c.cuadra) {
                <p class="bien">El libro cuadra: {{ c.debitos | dinero }} en cargos y lo mismo en abonos.</p>
              } @else {
                <p class="error">El libro no cuadra: {{ c.asientosDescuadrados }} asientos y {{ c.saldosQueNoCoinciden }} saldos por revisar.</p>
              }
            } @else {
              <p class="suave">Vuelve a sumar todos los movimientos y los compara con cada saldo.</p>
            }
          </div>
        </section>
      }

      @if (cuentas().length && rol === 'Cliente') {
        <section class="caja" aria-labelledby="t-mias">
          <header><h2 id="t-mias">Tus cuentas</h2><span class="suave">Saldo de hoy</span></header>
          <ul class="mias">
            @for (c of cuentas(); track c.id) {
              <li>
                <p><a [routerLink]="['/cuentas', c.id]">Cuenta N.º {{ c.id }}</a><span class="suave">En {{ c.moneda === 'PEN' ? 'soles' : 'dólares' }}</span></p>
                <strong class="numero">{{ c.saldo | dinero: c.moneda }}</strong>
              </li>
            }
          </ul>
        </section>
      } @else if (cuentas().length) {
        <section class="caja" aria-labelledby="t-clientes">
          <header><h2 id="t-clientes">Cuentas de clientes</h2></header>
          <div class="tabla">
            <table>
              <thead><tr>
                  <th scope="col">Cuenta</th>
                  <th scope="col">Titular</th>
                  <th scope="col" class="numero">Saldo</th>
                  @if (rol === 'Operador') { <th scope="col">Depositar</th> }
                </tr></thead>
              <tbody>
                @for (c of cuentas(); track c.id) {
                  <tr>
                    <td><a [routerLink]="['/cuentas', c.id]">N.º {{ c.id }}</a></td>
                    <td>{{ c.titular }}</td>
                    <td class="numero">{{ c.saldo | dinero: c.moneda }}</td>
                    @if (rol === 'Operador') {
                      <td>
                        <form (ngSubmit)="depositar(c, monto)">
                          <input #monto type="number" min="0.01" step="0.01" [attr.aria-label]="'Monto para la cuenta ' + c.id" />
                          <button class="segundo" [disabled]="ocupado()">Depositar</button>
                        </form>
                      </td>
                    }
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </section>
      } @else if (!ocupado()) {
        <p>{{ rol === 'Cliente' ? 'Todavía no tienes cuentas. Abre la primera.' : 'Ningún cliente abrió una cuenta todavía.' }}</p>
      }

      @if (hayMas()) { <div><button class="segundo" type="button" (click)="cargar()">Mostrar más</button></div> }

      @if (rol === 'Cliente') {
        <section class="caja" aria-labelledby="t-abrir">
          <header><h2 id="t-abrir">Abrir una cuenta</h2></header>
          <div class="cuerpo">
            <p class="suave">Empieza en cero. El dinero entra por caja: Olga, la operadora, hace los depósitos.</p>
            <div class="abrir">
              <button type="button" [disabled]="ocupado()" (click)="abrir('PEN')">Abrir cuenta en soles</button>
              <button type="button" class="segundo" [disabled]="ocupado()" (click)="abrir('USD')">Abrir cuenta en dólares</button>
            </div>
          </div>
        </section>
      }
      <p class="bien" role="status">{{ aviso() }}</p>
      <p class="error" role="alert">{{ error() }}</p>
    </div>
  `,
  styles: `
    .abrir, .revision { display: flex; flex-wrap: wrap; gap: 0.75rem 1rem; align-items: center; }
    .mias { list-style: none; margin: 0; padding: 0; }
    .mias li {
      position: relative; display: flex; flex-wrap: wrap; justify-content: space-between; align-items: center;
      gap: 0.25rem 1rem; padding: 0.9rem 1.35rem; border-bottom: 1px solid var(--raya);
    }
    .mias li:last-child { border-bottom: 0; }
    .mias li:hover { background: var(--bruma); }
    .mias li:last-child { border-radius: 0 0 var(--r-hoja) var(--r-hoja); }
    .mias a { display: block; font-size: 1.0625rem; font-weight: 600; }
    .mias a::after { content: ''; position: absolute; inset: 0; }
    .mias strong { font-size: 1.375rem; font-weight: 700; letter-spacing: -0.015em; }
    td:nth-child(3) { font-weight: 600; }
    td form { display: flex; gap: 0.5rem; }
    td input { width: 8rem; min-height: 2.75rem; }
    @media (max-width: 45rem) {
      .mias li { padding-inline: 1rem; }
      thead { display: none; }
      tr { display: grid; grid-template-columns: 4rem 1fr auto; border-bottom: 1px solid var(--raya); padding: 0.75rem 1rem; gap: 0.5rem; }
      tbody tr:last-child { border-bottom: 0; }
      td, td:first-child, td:last-child { padding: 0; border: 0; }
      td:nth-child(4) { grid-column: 1 / -1; }
      td input { flex: 1; min-width: 0; }
    }
  `,
})
export class Cuentas {
  private readonly api = inject(Api);
  protected readonly rol = inject(SesionActual).datos()?.rol;
  protected readonly cuentas = signal<Cuenta[]>([]);
  protected readonly hayMas = signal(false);
  protected readonly cuadre = signal<Cuadre | null>(null);
  protected readonly aviso = signal('');
  protected readonly error = signal('');
  protected readonly ocupado = signal(false);

  constructor() {
    this.cargar();
  }

  protected cargar() {
    this.hacer(this.api.cuentas(this.cuentas().at(-1)?.id), (nuevas) => {
      this.cuentas.update((c) => [...c, ...nuevas]);
      this.hayMas.set(nuevas.length === 50);
    });
  }

  protected abrir(moneda: Moneda) {
    this.hacer(this.api.abrir(moneda), (c) => {
      this.cuentas.update((todas) => [...todas, c]);
      this.aviso.set(`Abriste la cuenta N.º ${c.id}.`);
    });
  }

  protected depositar(cuenta: Cuenta, campo: HTMLInputElement) {
    const monto = campo.valueAsNumber;
    if (!(monto > 0)) return this.error.set('Escribe un monto mayor que cero.');
    this.hacer(this.api.depositar(cuenta.id, monto), () => {
      campo.value = '';
      this.cuentas.update((todas) => todas.map((c) => (c.id === cuenta.id ? { ...c, saldo: c.saldo + monto } : c)));
      this.aviso.set(`Depositaste ${dinero(monto, cuenta.moneda)} en la cuenta N.º ${cuenta.id}.`);
    });
  }

  protected comprobar() {
    this.hacer(this.api.cuadre(), (c) => this.cuadre.set(c));
  }

  private hacer<T>(pedido: import('rxjs').Observable<T>, bien: (valor: T) => void) {
    this.ocupado.set(true);
    this.aviso.set('');
    this.error.set('');
    pedido.subscribe({
      next: (v) => { this.ocupado.set(false); bien(v); },
      error: (e) => { this.ocupado.set(false); this.error.set(explicar(e)); },
    });
  }
}
