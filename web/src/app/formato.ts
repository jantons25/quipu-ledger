import { Pipe, PipeTransform } from '@angular/core';
import { Moneda } from './api';

const numero = new Intl.NumberFormat('es-PE', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
const cuando = new Intl.DateTimeFormat('es-PE', {
  timeZone: 'America/Lima', day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit', hourCycle: 'h23',
});

export const dinero = (monto: number, moneda: Moneda = 'PEN') =>
  `${moneda === 'PEN' ? 'S/' : 'US$'} ${numero.format(monto)}`;

/** Día del mes en Lima, sin importar dónde esté el navegador. */
export const diaEnLima = (fecha: string) => new Date(Date.parse(fecha) - 5 * 3_600_000).getUTCDate();
export const mesEnLima = (ahora = Date.now()) => new Date(ahora - 5 * 3_600_000).toISOString().slice(0, 7);

export function limitesDelMes(mes: string) {
  const [a, m] = mes.split('-').map(Number);
  const dias = new Date(Date.UTC(a, m, 0)).getUTCDate();
  return { desde: `${mes}-01`, hasta: `${mes}-${dias}`, dias };
}

@Pipe({ name: 'dinero' })
export class DineroPipe implements PipeTransform {
  transform = dinero;
}

@Pipe({ name: 'cuando' })
export class CuandoPipe implements PipeTransform {
  transform = (fecha: string) => cuando.format(new Date(fecha));
}
