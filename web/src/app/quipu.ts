import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Estado, Moneda } from './api';
import { diaEnLima, dinero, limitesDelMes } from './formato';

export interface Cordon { dia: number; abono: number; cargo: number; abonos: number; cargos: number }

export function trenzar(estado: Estado): Cordon[] {
  const dias = new Map<number, Cordon>();
  for (const m of estado.movimientos) {
    const dia = diaEnLima(m.fecha);
    const c = dias.get(dia) ?? { dia, abono: 0, cargo: 0, abonos: 0, cargos: 0 };
    c.abono += m.abono;
    c.cargo += m.cargo;
    if (m.abono > 0) c.abonos++;
    else c.cargos++;
    dias.set(dia, c);
  }
  return [...dias.values()].sort((a, b) => a.dia - b.dia);
}

const ALTO = 96;
const MAXIMO_NUDOS = 7;

/** El mes como un quipu: un cordón por día, abonos hacia arriba, cargos hacia abajo, un nudo por movimiento. */
@Component({
  selector: 'app-quipu',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <figure>
      <svg viewBox="0 0 760 240" role="img" [attr.aria-label]="resumen()">
        <path class="madre" d="M8 118 C 190 112, 380 124, 752 118" />
        @for (c of cordones(); track c.clave) {
          <g [class]="c.clase">
            <title>{{ c.titulo }}</title>
            <path class="hilo" [attr.d]="c.trazo" />
            @for (y of c.nudos; track $index) {
              <ellipse [attr.cx]="c.x" [attr.cy]="y" rx="4.6" ry="3.4" />
            }
          </g>
        }
        @for (d of marcas(); track d.dia) {
          <text [attr.x]="d.x" y="236">{{ d.dia }}</text>
        }
      </svg>
      <figcaption>
        Cada cordón es un día. <span class="abono">Hacia arriba, lo que entró</span>;
        <span class="cargo">hacia abajo, lo que salió</span>. Más largo es más dinero y cada nudo es un movimiento,
        hasta siete.
      </figcaption>
    </figure>
  `,
  styles: `
    figure { margin: 0; background: var(--hoja); padding: 1rem; }
    svg { display: block; width: 100%; height: auto; }
    path { fill: none; stroke-linecap: round; }
    .madre { stroke: var(--tinta); stroke-width: 5; }
    .hilo { stroke: currentColor; stroke-width: 2.2; }
    ellipse { fill: currentColor; }
    g { color: var(--cochinilla); }
    g.entra { color: var(--chilca); }
    text { font-size: 12px; fill: var(--suave); text-anchor: middle; font-variant-numeric: tabular-nums; }
    @media (max-width: 45rem) { text { font-size: 26px; } }
    figcaption { color: var(--suave); margin-top: 0.5rem; max-width: 72ch; }
  `,
})
export class Quipu {
  readonly estado = input.required<Estado>();
  readonly moneda = input<Moneda>('PEN');

  private readonly dias = computed(() => limitesDelMes(this.estado().desde.slice(0, 7)).dias);
  private readonly tramas = computed(() => trenzar(this.estado()));
  private x = (dia: number) => 24 + ((dia - 1) * 712) / (this.dias() - 1);

  readonly marcas = computed(() => [1, 5, 10, 15, 20, 25, this.dias()].map((dia) => ({ dia, x: this.x(dia) })));

  readonly resumen = computed(() => {
    const e = this.estado();
    return `En el mes entraron ${dinero(e.totalAbonos, this.moneda())} y salieron ${dinero(e.totalCargos, this.moneda())}
      en ${this.tramas().length} días con movimientos. El detalle está en la tabla.`;
  });

  readonly cordones = computed(() => {
    const dias = this.tramas();
    // Logaritmo: un sueldo y un pasaje caben en el mismo dibujo.
    const tope = Math.log1p(Math.max(1, ...dias.flatMap((d) => [d.abono, d.cargo])));
    return dias.flatMap((d) =>
      ([[d.abono, d.abonos, -1], [d.cargo, d.cargos, 1]] as const)
        .filter(([monto]) => monto > 0)
        .map(([monto, veces, lado]) => {
          const x = this.x(d.dia);
          const largo = 22 + (ALTO - 22) * (Math.log1p(monto) / tope);
          const nudos = Math.min(veces, MAXIMO_NUDOS);
          return {
            clave: `${d.dia}${lado}`,
            clase: lado < 0 ? 'entra' : 'sale',
            x,
            titulo: `Día ${d.dia}: ${lado < 0 ? 'entró' : 'salió'} ${dinero(monto, this.moneda())} en ${veces} mov.`,
            trazo: `M${x} 118 q ${lado * 3} ${(lado * largo) / 2} 0 ${lado * largo}`,
            nudos: Array.from({ length: nudos }, (_, i) => 118 + lado * (largo - 4 - i * Math.min(9, (largo - 12) / nudos))),
          };
        }),
    );
  });
}
