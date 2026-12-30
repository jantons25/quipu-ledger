import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Transferir } from './transferir';

describe('transferir', () => {
  let f: ComponentFixture<Transferir>;
  let http: HttpTestingController;
  const el = () => f.nativeElement as HTMLElement;
  const estable = async () => { await f.whenStable(); f.detectChanges(); };

  beforeEach(async () => {
    localStorage.clear();
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    f = TestBed.createComponent(Transferir);
    http = TestBed.inject(HttpTestingController);
    f.detectChanges();
    http.expectOne((r) => r.url === '/api/cuentas').flush([{ id: 3, titular: 'Ana', moneda: 'PEN', saldo: 100, abiertaEl: '' }]);
    await estable();
    for (const [nombre, valor] of [['destino', '4'], ['monto', '12.5'], ['descripcion', 'Almuerzo']]) {
      const campo = el().querySelector<HTMLInputElement>(`[name=${nombre}]`)!;
      campo.value = valor;
      campo.dispatchEvent(new Event('input'));
    }
    await estable();
  });

  const enviar = async () => {
    el().querySelector('form')!.dispatchEvent(new Event('submit'));
    await estable();
    return http.expectOne('/api/transferencias');
  };
  const clave = (r: { request: { headers: { get(n: string): string | null } } }) => r.request.headers.get('Idempotency-Key');

  it('después de un corte repite el mismo pago con la misma clave', async () => {
    const primero = await enviar();
    expect(primero.request.body).toEqual({ origenId: 3, destinoId: 4, monto: 12.5, descripcion: 'Almuerzo' });
    primero.error(new ProgressEvent('error'));
    await estable();
    expect(el().textContent).toContain('no se cobrará otra vez');
    expect(el().querySelector<HTMLInputElement>('[name=monto]')!.disabled).toBe(true);

    const segundo = await enviar();
    expect(clave(segundo)).toBe(clave(primero));
    segundo.flush({ id: 9, origenId: 3, destinoId: 4, monto: 12.5, descripcion: 'Almuerzo', asientoId: 1, creadaEl: '' });
    await estable();
    expect(el().textContent).toContain('Enviaste S/ 12.50');
  });

  it('después de un rechazo usa una clave nueva y muestra el motivo', async () => {
    const primero = await enviar();
    primero.flush({ title: 'La cuenta 3 no tiene saldo suficiente' }, { status: 409, statusText: 'Conflict' });
    await estable();
    expect(el().textContent).toContain('no tiene saldo suficiente');
    expect(clave(await enviar())).not.toBe(clave(primero));
  });
});
