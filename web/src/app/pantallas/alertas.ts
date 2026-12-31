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
      <p class="suave">Pagos fuera de lo habitual. Un agente reúne las pruebas y propone; una persona decide.</p>
      <p class="error" role="alert">{{ error() }}</p>
      @if (alertas(); as lista) {
        @if (lista.length) {
          <div class="partes hoja">
            <ul aria-label="Lista de alertas">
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
            @if (elegida(); as a) {
              <article>
                <header><h2>{{ a.monto | dinero }} de {{ a.origen }}</h2><app-etiqueta [alerta]="a" /></header>
                <p>{{ a.motivo }}. Lo envió a {{ a.destino }} el {{ a.creadaEl | cuando }} con el texto
                  «{{ a.descripcion }}». <a [routerLink]="['/cuentas', a.origenId]">Ver la cuenta</a></p>
                @if (a.veredicto; as v) {
                  <section>
                    <h3>El agente propone: {{ DECISION[v.decision].toLowerCase() }} <small>Confianza {{ v.confianza }}</small></h3>
                    @if (v.intentoDeManipulacion) {
                      <p class="error">Un texto de este pago intentó darle órdenes al agente.</p>
                    }
                    @if (a.modelo === 'simulado') {
                      <p class="suave">Propuesta de ejemplo: el agente está en modo simulado y no usa inteligencia artificial.</p>
                    }
                    <p>{{ v.resumen }}</p>
                    <ul class="pruebas">
                      @for (e of v.evidencias; track $index) { <li>{{ e.porque }} <span class="suave">{{ e.id }}</span></li> }
                    </ul>
                    @if (v.politicas.length) { <p class="suave">Políticas que aplicó: {{ v.politicas.join(', ') }}</p> }
                  </section>
                } @else if (a.sinVeredictoPorque) {
                  <p>El agente no llegó a una propuesta: {{ a.sinVeredictoPorque }}. Revisa el caso a mano.</p>
                } @else {
                  <p role="status">{{ SITUACION[a.situacion] }}. Esta página se actualiza sola.</p>
                }
                @if (a.decision) {
                  <p class="cierre"><strong>{{ a.decididaPor }}</strong> decidió: {{ DECISION[a.decision].toLowerCase() }}.
                    {{ a.comentario }}</p>
                } @else if (a.situacion === 'EsperandoDecision' && rol === 'Operador') {
                  <form>
                    <label>Por qué lo decides (opcional)
                      <textarea name="comentario" rows="2" maxlength="500" [(ngModel)]="comentario"></textarea>
                    </label>
                    <div class="botones">
                      <button type="button" class="fraude" [disabled]="ocupado()" (click)="decidir(a, 'Fraude')">Es fraude</button>
                      <button type="button" class="segundo" [disabled]="ocupado()" (click)="decidir(a, 'Legitimo')">Es legítimo</button>
                    </div>
                    <p class="suave">Tu decisión queda registrada y no se puede cambiar. No devuelve el dinero.</p>
                  </form>
                }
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
    .partes { display: grid; grid-template-columns: minmax(0, 19rem) minmax(0, 1fr); overflow: hidden; }
    .partes > ul { list-style: none; margin: 0; padding: 0; max-height: 78dvh; overflow-y: auto; border-right: 1px solid var(--raya); }
    .partes > ul button {
      width: 100%; display: grid; justify-content: start; justify-items: start; gap: 0.3rem; padding: 0.9rem 1.25rem;
      text-align: left; font-weight: 400; background: transparent; color: var(--tinta); border: 0; border-bottom: 1px solid var(--raya); border-radius: 0;
    }
    .partes > ul button:hover { background: var(--fondo); }
    .partes > ul button[aria-pressed='true'] { background: var(--bruma); }
    .partes > ul button:focus-visible { outline-offset: -3px; }
    .partes > ul strong { font-size: 1.125rem; font-weight: 600; font-variant-numeric: tabular-nums; }
    article { padding: clamp(1.1rem, 3vw, 2rem); display: grid; gap: 1.25rem; align-content: start; }
    article header { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: center; gap: 0.5rem 1rem; }
    article h2 { font-size: clamp(1.4rem, 1.1rem + 1.2vw, 1.875rem); font-weight: 700; letter-spacing: -0.02em; }
    article > p, li { overflow-wrap: anywhere; }
    section { display: grid; gap: 0.8rem; }
    h3 { font-size: 1.25rem; font-weight: 600; }
    small { display: inline-block; font-size: 1rem; font-weight: 400; color: var(--suave); margin-left: 0.5rem; }
    .pruebas { list-style: none; margin: 0; padding: 0; display: grid; gap: 0.6rem; }
    .pruebas li { position: relative; padding-left: 1.75rem; }
    .pruebas li::before {
      content: ''; position: absolute; left: 0; top: 0.2rem; width: 1rem; height: 1rem; border-radius: 50%; border: 2px solid var(--anil);
      background: radial-gradient(circle, var(--anil) 34%, transparent 38%);
    }
    form { display: grid; gap: 0.9rem; background: var(--fondo); border-radius: var(--r-hoja); padding: 1.25rem; }
    .botones { display: flex; flex-wrap: wrap; gap: 0.75rem; }
    .fraude { background: var(--cochinilla); }
    .fraude:hover { background: #7f0f3c; }
    .cierre { background: var(--fondo); border-radius: var(--r-hoja); padding: 1rem 1.25rem; }
    @media (max-width: 56rem) {
      .partes { grid-template-columns: minmax(0, 1fr); }
      .partes > ul { max-height: 15rem; border-right: 0; border-bottom: 1px solid var(--raya); }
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
