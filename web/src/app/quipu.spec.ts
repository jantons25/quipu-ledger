import { TestBed } from '@angular/core/testing';
import { Estado } from './api';
import { limitesDelMes, mesEnLima } from './formato';
import { Quipu, trenzar } from './quipu';

const linea = (fecha: string, cargo: number, abono: number) => ({
  asientoId: 1, fecha, descripcion: '', cargo, abono, saldo: 0,
});
const estado = (movimientos: Estado['movimientos']): Estado => ({
  cuentaId: 1, desde: '2026-02-01', hasta: '2026-02-28', saldoInicial: 0, totalCargos: 0, totalAbonos: 0, saldoFinal: 0, movimientos,
});

describe('quipu', () => {
  it('agrupa por día de Lima, no por día de Londres', () => {
    // Las 04:59 UTC del 2 de febrero todavía son el día 1 en Lima.
    const dias = trenzar(estado([
      linea('2026-02-02T04:59:00+00:00', 10, 0),
      linea('2026-02-01T12:00:00-05:00', 0, 25),
      linea('2026-02-02T05:00:00+00:00', 5, 0),
    ]));
    expect(dias).toEqual([
      { dia: 1, abono: 25, cargo: 10, abonos: 1, cargos: 1 },
      { dia: 2, abono: 0, cargo: 5, abonos: 0, cargos: 1 },
    ]);
  });

  it('dibuja un nudo por movimiento, hasta siete', () => {
    const f = TestBed.createComponent(Quipu);
    f.componentRef.setInput('estado', estado([
      ...Array.from({ length: 12 }, () => linea('2026-02-03T12:00:00-05:00', 1, 0)),
      linea('2026-02-05T12:00:00-05:00', 0, 1),
    ]));
    f.detectChanges();
    const el: HTMLElement = f.nativeElement;
    expect(el.querySelectorAll('g.sale ellipse')).toHaveLength(7);
    expect(el.querySelectorAll('g.entra ellipse')).toHaveLength(1);
    expect(el.querySelector('svg')?.getAttribute('aria-label')).toContain('2 días');
  });
});

describe('meses', () => {
  it('conoce el último día', () => {
    expect(limitesDelMes('2028-02')).toEqual({ desde: '2028-02-01', hasta: '2028-02-29', dias: 29 });
    expect(limitesDelMes('2026-12').hasta).toBe('2026-12-31');
  });

  it('cambia a medianoche de Lima', () => {
    expect(mesEnLima(Date.parse('2027-01-01T04:59:00Z'))).toBe('2026-12');
    expect(mesEnLima(Date.parse('2027-01-01T05:00:00Z'))).toBe('2027-01');
  });
});
