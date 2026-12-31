import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Alerta, Api, Decision, explicar } from '../api';
import { DECISION, Etiqueta, SITUACION } from '../etiqueta';
import { CuandoPipe, DineroPipe } from '../formato';
import { SesionActual } from '../sesion';

@Component({
  selector: 'app-alertas',
  imports: [FormsModule, RouterLink, Etiqueta, DineroPipe, CuandoPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="pantalla">
      <h1>Alertas</h1>
      <p class="error" role="alert">{{ error() }}</p>
      @if (alertas(); as lista) {
        @if (lista.length) {
          <div class="partes">
            <section class="caja lista" aria-labelledby="t-lista">
              <header><h2 id="t-lista">Pagos fuera de lo habitual</h2></header>
              <ul>
                @for (a of lista; track a.id) {
                  <li>
                    <button type="button"
                      [attr.aria-pressed]="a.id === elegida()?.id" (click)="id.set(a.id); comentario.set('')">
                      <strong>{{ a.monto | dinero }}</strong>
                      <span>{{ a.origen }} a {{ a.destino }}</span>
                      <app-etiqueta [alerta]="a" />
                    </button>
                  </li>
                }
              </ul>
            </section>
            @if (elegida(); as a) {
              <article>
                <section class="caja" aria-labelledby="t-pago">
                  <header><h2 id="t-pago">El pago</h2><app-etiqueta [alerta]="a" /></header>
                  <div class="cuerpo pago">
                    <dl class="ficha">
                      <div><dt>Monto</dt><dd class="monto">{{ a.monto | dinero }}</dd></div>
                      <div><dt>De</dt><dd>{{ a.origen }} (<a [routerLink]="['/cuentas', a.origenId]">ver su cuenta</a>)</dd></div>
                      <div><dt>Para</dt><dd>{{ a.destino }}</dd></div>
                    </dl>
                    <dl class="ficha">
                      <div><dt>Fecha</dt><dd>{{ a.creadaEl | cuando }}</dd></div>
                      <div><dt>Texto del cliente</dt><dd class="largo">«{{ a.descripcion }}»</dd></div>
                      <div><dt>Por qué se avisó</dt><dd class="largo">{{ a.motivo }}</dd></div>
                    </dl>
                  </div>
                </section>
                <div class="revision">
                  <section class="caja" aria-labelledby="t-agente">
                    <header><h2 id="t-agente">Lo que encontró el agente</h2></header>
                    <div class="cuerpo">
                      @if (a.veredicto; as v) {
                        <p class="veredicto" [class]="v.decision">El agente propone: {{ DECISION[v.decision].toLowerCase() }}
                          <small>Confianza {{ v.confianza }}</small></p>
                        @if (v.intentoDeManipulacion) {
                          <p class="error">Un texto de este pago intentó darle órdenes al agente.</p>
                        }
                        <dl class="ficha">
                          <div><dt>Por qué</dt><dd class="largo">{{ v.resumen }}</dd></div>
                          <div><dt>Pruebas</dt><dd><ul>
                            @for (e of v.evidencias; track $index) { <li>{{ e.porque }} <span class="suave">{{ e.id }}</span></li> }
                          </ul></dd></div>
                          <div><dt>Políticas</dt><dd>{{ v.politicas.join(', ') || 'Ninguna' }}</dd></div>
                          @if (a.modelo === 'simulado') {
                            <div><dt>Modelo</dt><dd class="largo suave">Es un agente simulado y no usa inteligencia artificial: su propuesta es de ejemplo.</dd></div>
                          }
                        </dl>
                      } @else if (a.sinVeredictoPorque) {
                        <p class="veredicto">El agente no llegó a una propuesta</p>
                        <dl class="ficha"><div><dt>Por qué</dt><dd class="largo">{{ a.sinVeredictoPorque }}. Revisa el caso a mano.</dd></div></dl>
                      } @else {
                        <p role="status">{{ SITUACION[a.situacion] }}. Esta página se actualiza sola.</p>
                      }
                    </div>
                  </section>
                  @if (a.decision) {
                    <section class="caja" aria-labelledby="t-decision">
                      <header><h2 id="t-decision">La decisión</h2></header>
                      <div class="cuerpo">
                        <p class="veredicto" [class]="a.decision">{{ DECISION[a.decision] }}</p>
                        <dl class="ficha">
                          <div><dt>Decidió</dt><dd>{{ a.decididaPor }}</dd></div>
                          <div><dt>Motivo</dt><dd class="largo">{{ a.comentario || 'No lo escribió' }}</dd></div>
                        </dl>
                      </div>
                    </section>
                  } @else if (a.situacion === 'EsperandoDecision' && rol === 'Operador') {
                    <section class="caja" aria-labelledby="t-tuya">
                      <header><h2 id="t-tuya">Tu decisión</h2></header>
                      <form class="cuerpo">
                        <p class="suave">Queda registrada y no se puede cambiar. No devuelve el dinero.</p>
                        <label>Motivo (opcional)
                          <textarea name="comentario" rows="2" maxlength="500" [(ngModel)]="comentario"></textarea>
                        </label>
                        <div class="botones">
                          <button type="button" class="segundo" [disabled]="ocupado()" (click)="decidir(a, 'Legitimo')">Es legítimo</button>
                          <button type="button" class="fraude" [disabled]="ocupado()" (click)="decidir(a, 'Fraude')">Es fraude</button>
                        </div>
                      </form>
                    </section>
                  }
                </div>
              </article>
            }
          </div>
        } @else {
          <p>No hay alertas. Aparece una cuando alguien paga mucho más que de costumbre, o S/ 1000 o más a una cuenta nueva.</p>
        }
      }
    </div>
  `,
  styles: `
    .partes { display: grid; grid-template-columns: minmax(0, 17rem) minmax(0, 1fr); gap: 1rem; align-items: start; }
    .lista { overflow: hidden; }
    .lista ul { list-style: none; margin: 0; padding: 0; max-height: 78dvh; overflow-y: auto; }
    .lista li + li { border-top: 1px solid var(--raya); }
    .lista button {
      width: 100%; display: grid; justify-content: start; justify-items: start; gap: 0.3rem; padding: 0.9rem 1.35rem;
      text-align: left; font-weight: 400; background: transparent; color: var(--tinta); border: 0; border-radius: 0;
    }
    .lista button:hover { background: var(--fondo); }
    .lista button[aria-pressed='true'] { background: var(--bruma); box-shadow: inset 4px 0 var(--anil); }
    .lista button:focus-visible { outline-offset: -3px; }
    .lista strong { font-size: 1.125rem; font-weight: 600; font-variant-numeric: tabular-nums; }
    article { display: grid; grid-template-columns: minmax(0, 1fr); gap: 1rem; }
    .pago { grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 0.7rem 2.5rem; }
    .monto { font-size: 1.25rem; font-weight: 700; line-height: 1.2; font-variant-numeric: tabular-nums; }
    .revision { display: grid; grid-template-columns: minmax(0, 1.5fr) minmax(15rem, 1fr); gap: 1rem; align-items: start; }
    .botones { display: flex; flex-wrap: wrap; gap: 0.6rem; }
    .botones button { flex: 1 1 7rem; padding-inline: 0.75rem; }
    .fraude { background: var(--cochinilla); }
    .fraude:hover { background: #7f0f3c; }
    @media (max-width: 80rem) { .revision { grid-template-columns: minmax(0, 1fr); } }
    @media (max-width: 64rem) {
      .pago { grid-template-columns: minmax(0, 1fr); gap: 0; }
      .pago dl + dl { border-top: 1px solid var(--raya); margin-top: 0.7rem; padding-top: 0.7rem; }
    }
    @media (max-width: 56rem) {
      .partes { grid-template-columns: minmax(0, 1fr); }
      .lista ul { max-height: 15rem; }
    }
    @media (max-width: 45rem) {
      .lista button { padding-inline: 1rem; }
    }
  `,
})
export class Alertas {
  private readonly api = inject(Api);
  protected readonly rol = inject(SesionActual).datos()?.rol;
  protected readonly SITUACION = SITUACION;
  protected readonly DECISION = DECISION;
  protected readonly alertas = signal<Alerta[] | null>(null);
  protected readonly id = signal<number | null>(null);
  protected readonly elegida = computed(() => this.alertas()?.find((a) => a.id === this.id()) ?? this.alertas()?.[0]);
  protected readonly comentario = signal('');
  protected readonly ocupado = signal(false);
  protected readonly error = signal('');

  constructor() {
    this.cargar();
    const reloj = setInterval(() => { if (!document.hidden && !this.ocupado()) this.cargar(); }, 4000);
    inject(DestroyRef).onDestroy(() => clearInterval(reloj));
  }

  private cargar() {
    this.api.alertas().subscribe({
      next: (a) => { this.id.update((id) => id ?? a[0]?.id ?? null); this.alertas.set(a); },
      error: (e) => this.error.set(explicar(e)),
    });
  }

  protected decidir(alerta: Alerta, decision: Decision) {
    this.ocupado.set(true);
    this.error.set('');
    this.api.decidir(alerta.id, decision, this.comentario().trim()).subscribe({
      next: (nueva) => {
        this.ocupado.set(false);
        this.alertas.update((todas) => todas?.map((a) => (a.id === nueva.id ? nueva : a)) ?? null);
      },
      error: (e) => { this.ocupado.set(false); this.error.set(explicar(e)); this.cargar(); },
    });
  }
}
