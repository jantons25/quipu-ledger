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

const ALTO = 176;
const MINIMO = 20;
const MAXIMO_NUDOS = 7;

/** El mes como un quipu: un cordón por día, abonos hacia arriba, cargos hacia abajo, un nudo por movimiento. */
@Component({
  selector: 'app-quipu',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <figure>
      <svg viewBox="0 0 760 236" role="img" [attr.aria-label]="resumen()">
        <path class="madre" [attr.d]="madre()" />
        @for (c of cordones(); track c.clave) {
          <g [class]="c.clase">
            <title>{{ c.titulo }}</title>
            <path class="hilo" [attr.d]="c.trazo" />
            @for (n of c.nudos; track $index) {
              <ellipse [attr.cx]="n.x" [attr.cy]="n.y" rx="5" ry="3.7" />
            }
          </g>
        }
        @for (d of marcas(); track d.dia) {
          <text [attr.x]="d.x" y="230">{{ d.dia }}</text>
        }
      </svg>
      <figcaption>
        <ul>
          <li><span class="abono">Hacia arriba</span> lo que entró ese día</li>
          <li><span class="cargo">Hacia abajo</span> lo que salió ese día</li>
          <li><span>Más largo</span> más dinero</li>
          <li><span>Cada nudo</span> un movimiento, hasta siete</li>
        </ul>
      </figcaption>
    </figure>
  `,
  styles: `
    figure { margin: 0; }
    svg { display: block; width: 100%; height: auto; }
    path { fill: none; stroke-linecap: round; }
    .madre { stroke: var(--tinta); stroke-width: 5; }
    .hilo { stroke: currentColor; stroke-width: 2.4; }
    ellipse { fill: currentColor; }
    g { color: var(--cochinilla); }
    g.entra { color: var(--chilca); }
    text { font-size: 10px; fill: var(--suave); text-anchor: middle; font-variant-numeric: tabular-nums; }
    ul {
      list-style: none; margin: 1rem 0 0; padding: 0.9rem 0 0; border-top: 1px solid var(--raya); font-size: 0.9375rem; color: var(--suave);
      display: grid; grid-template-columns: repeat(auto-fit, minmax(10.5rem, 1fr)); gap: 0.6rem 1.25rem;
    }
    li span { display: block; font-weight: 600; }
    li span:not([class]) { color: var(--tinta); }
    @media (max-width: 45rem) {
      ul { grid-template-columns: minmax(0, 1fr); gap: 0.4rem; }
      li { display: grid; grid-template-columns: 6.75rem minmax(0, 1fr); gap: 1rem; }
      text { font-size: 26px; }
      .madre { stroke-width: 9; }
      .hilo { stroke-width: 4.4; }
      ellipse { rx: 8.5px; ry: 6.5px; }
    }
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

  /** Los dos lados comparten escala: el eje se ubica donde quepan el día que más entró y el que más salió. */
  private readonly escala = computed(() => {
    const dias = this.tramas();
    // Raíz cuadrada: un sueldo y un pasaje caben en el mismo dibujo.
    const [sube, baja] = [Math.max(0, ...dias.map((d) => d.abono)), Math.max(0, ...dias.map((d) => d.cargo))].map(Math.sqrt);
    const k = (ALTO - 2 * MINIMO) / (sube + baja || 1);
    return { eje: 12 + MINIMO + k * sube, largo: (monto: number) => MINIMO + k * Math.sqrt(monto) };
  });
  readonly madre = computed(() => {
    const y = this.escala().eje;
    return `M8 ${y} C 190 ${y - 5}, 380 ${y + 5}, 752 ${y}`;
  });

  readonly cordones = computed(() => {
    const dias = this.tramas();
    const { eje, largo: medir } = this.escala();
    return dias.flatMap((d) =>
      ([[d.abono, d.abonos, -1], [d.cargo, d.cargos, 1]] as const)
        .filter(([monto]) => monto > 0)
        .map(([monto, veces, lado]) => {
          const x = this.x(d.dia);
          const largo = medir(monto);
          const curva = d.dia % 2 ? -4 : 4;
          const paso = Math.min(9.5, (largo - 12) / Math.min(veces, MAXIMO_NUDOS));
          const nudos = Math.min(veces, MAXIMO_NUDOS);
          return {
            clave: `${d.dia}${lado}`,
            clase: lado < 0 ? 'entra' : 'sale',
            x,
            titulo: `Día ${d.dia}: ${lado < 0 ? 'entró' : 'salió'} ${dinero(monto, this.moneda())} en ${veces} mov.`,
            trazo: `M${x} ${eje} q ${curva} ${(lado * largo) / 2} 0 ${lado * largo}`,
            nudos: Array.from({ length: nudos }, (_, i) => {
              const t = (largo - 7 - i * paso) / largo;
              return { x: x + 2 * curva * t * (1 - t), y: eje + lado * largo * t };
            }),
          };
        }),
    );
  });
}
