import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Alerta, Decision, Situacion } from './api';

export const DECISION: Record<Decision, string> = { Fraude: 'Fraude', Legitimo: 'Legítimo', NoConcluyente: 'No concluyente' };
export const SITUACION: Record<Situacion, string> = {
  PorEnviar: 'Por enviar al agente',
  Investigando: 'El agente investiga',
  EsperandoDecision: 'Por decidir',
  Cerrada: 'Cerrada',
};

/** El estado de una alerta con palabra, color y dibujo, para no depender solo del color. */
@Component({
  selector: 'app-etiqueta',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let a = alerta();
    <span [class]="a.decision ?? a.situacion">
      <svg aria-hidden="true" width="12" height="12" viewBox="0 0 12 12">
        @switch (a.decision) {
          @case ('Fraude') { <circle cx="6" cy="6" r="4" fill="currentColor" /> }
          @case ('Legitimo') { <path d="M2 6.5l2.8 2.8L10 3.4" /> }
          @case ('NoConcluyente') { <path d="M2 6h8" /> }
          @default { <circle cx="6" cy="6" r="3.6" /> }
        }
      </svg>
      {{ a.decision ? DECISION[a.decision] : SITUACION[a.situacion] }}
    </span>
  `,
  styles: `
    :host { display: inline-flex; }
    span {
      display: inline-flex; align-items: center; gap: 0.45rem; padding: 0.2rem 0.75rem 0.2rem 0.55rem; border-radius: 999px;
      font-size: 0.84375rem; font-weight: 600; white-space: nowrap; color: var(--tinta); background: #e6e9f1;
    }
    path, circle { fill: none; stroke: currentColor; stroke-width: 2.2; stroke-linecap: round; stroke-linejoin: round; }
    circle[fill] { fill: currentColor; stroke: none; }
    .EsperandoDecision { color: #6e4c00; background: var(--qolle-claro); }
    .Fraude { color: var(--cochinilla); background: var(--cochinilla-clara); }
    .Legitimo { color: var(--chilca); background: var(--chilca-clara); }
  `,
})
export class Etiqueta {
  readonly alerta = input.required<Pick<Alerta, 'decision' | 'situacion'>>();
  protected readonly DECISION = DECISION;
  protected readonly SITUACION = SITUACION;
}
