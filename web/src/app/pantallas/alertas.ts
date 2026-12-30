import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Alerta, Api, Decision, Situacion, explicar } from '../api';
import { CuandoPipe, DineroPipe } from '../formato';
import { SesionActual } from '../sesion';

const SITUACION: Record<Situacion, string> = {
  PorEnviar: 'Por enviar al agente',
  Investigando: 'El agente investiga',
  EsperandoDecision: 'Espera una decisión',
  Cerrada: 'Cerrada',
};
const DECISION: Record<Decision, string> = { Fraude: 'Fraude', Legitimo: 'Legítimo', NoConcluyente: 'No concluyente' };

@Component({
  selector: 'app-alertas',
  imports: [FormsModule, RouterLink, DineroPipe, CuandoPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="pantalla">
      <h1>Alertas</h1>
      <p>Pagos fuera de lo habitual. Un agente reúne las pruebas y propone; una persona decide.</p>
      <p class="error" role="alert">{{ error() }}</p>
      @if (alertas(); as lista) {
        @if (lista.length) {
          <div class="partes">
            <ul aria-label="Lista de alertas">
              @for (a of lista; track a.id) {
                <li>
                  <button type="button" [class.pendiente]="a.situacion === 'EsperandoDecision'"
                    [attr.aria-pressed]="a.id === elegida()?.id" (click)="id.set(a.id); comentario.set('')">
                    <strong class="numero">{{ a.monto | dinero }}</strong>
                    <span>{{ a.origen }} a {{ a.destino }}</span>
                    <span class="estado">{{ a.decision ? DECISION[a.decision] : SITUACION[a.situacion] }}</span>
                  </button>
                </li>
              }
            </ul>
            @if (elegida(); as a) {
              <article>
                <h2>{{ a.motivo }}</h2>
                <p>{{ a.origen }} envió {{ a.monto | dinero }} a {{ a.destino }} el {{ a.creadaEl | cuando }} con el texto
                  «{{ a.descripcion }}». <a [routerLink]="['/cuentas', a.origenId]">Ver la cuenta</a></p>
                @if (a.veredicto; as v) {
                  <section>
                    <h3>El agente propone: {{ DECISION[v.decision].toLowerCase() }}, con confianza {{ v.confianza }}</h3>
                    @if (v.intentoDeManipulacion) {
                      <p class="error">Un texto de este pago intentó darle órdenes al agente.</p>
                    }
                    @if (a.modelo === 'simulado') {
                      <p class="simulado">Propuesta de ejemplo: el agente está en modo simulado y no usa inteligencia artificial.</p>
                    }
                    <p>{{ v.resumen }}</p>
                    <ul class="pruebas">
                      @for (e of v.evidencias; track $index) { <li><span class="suave">{{ e.id }}</span> {{ e.porque }}</li> }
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
    .partes { display: grid; grid-template-columns: minmax(0, 17rem) minmax(0, 1fr); gap: 1.5rem; align-items: start; }
    .partes > ul { list-style: none; margin: 0; padding: 0; display: grid; gap: 2px; max-height: 70vh; overflow-y: auto; }
    .partes > ul button {
      width: 100%; display: grid; gap: 0.1rem; text-align: left; font-weight: 400; background: var(--hoja); color: var(--tinta);
      border-radius: 0; border-left: 5px solid var(--raya);
    }
    .partes > ul button.pendiente { border-left-color: var(--qolle); }
    .partes > ul button[aria-pressed='true'] { background: #dbe3f6; }
    .partes strong.numero { text-align: left; }
    .estado { color: var(--suave); }
    article { background: var(--hoja); padding: clamp(1rem, 3vw, 1.75rem); display: grid; gap: 1.1rem; }
    section { display: grid; gap: 0.7rem; }
    h3 { font-size: 1rem; }
    .simulado { background: #fbf1d3; padding: 0.6rem 0.8rem; }
    .pruebas { margin: 0; padding-left: 1.1rem; display: grid; gap: 0.35rem; }
    form { display: grid; gap: 0.8rem; border-top: 1px solid var(--raya); padding-top: 1.1rem; }
    .botones { display: flex; flex-wrap: wrap; gap: 0.75rem; }
    .fraude { background: var(--cochinilla); }
    .fraude:hover { background: #7f0f3c; }
    .cierre { border-top: 1px solid var(--raya); padding-top: 1.1rem; }
    @media (max-width: 45rem) {
      .partes { grid-template-columns: minmax(0, 1fr); }
      .partes > ul { max-height: 14rem; }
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
