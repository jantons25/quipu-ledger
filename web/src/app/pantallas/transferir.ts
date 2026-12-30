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
        <section class="hecha" role="status">
          <h2>Enviaste {{ t.monto | dinero: moneda() }} a la cuenta N.º {{ t.destinoId }}</h2>
          <p>Quedó registrada con el número {{ t.id }}.</p>
          <p><a [routerLink]="['/cuentas', t.origenId]">Ver los movimientos de tu cuenta</a></p>
          <div><button type="button" (click)="otra()">Hacer otra transferencia</button></div>
        </section>
      } @else {
        <form #f="ngForm" (ngSubmit)="enviar()">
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
      }
    </div>
  `,
  styles: `
    form { display: grid; gap: 1rem; max-width: 26rem; }
    .hecha { display: grid; gap: 0.75rem; background: var(--hoja); padding: 1.5rem; border-left: 5px solid var(--chilca); }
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
  protected readonly moneda = computed(() => this.cuentas().find((c) => c.id === this.origen())?.moneda ?? 'PEN');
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
