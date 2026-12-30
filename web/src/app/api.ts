import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';

export type Moneda = 'PEN' | 'USD';
export type Rol = 'Cliente' | 'Operador' | 'Auditor';
export type Situacion = 'PorEnviar' | 'Investigando' | 'EsperandoDecision' | 'Cerrada';
export type Decision = 'Fraude' | 'Legitimo' | 'NoConcluyente';

export interface Sesion { token: string; nombre: string; rol: Rol; venceEl: string }
export interface Cuenta { id: number; titular: string; moneda: Moneda; saldo: number; abiertaEl: string }
export interface Linea { asientoId: number; fecha: string; descripcion: string; cargo: number; abono: number; saldo: number }
export interface Estado {
  cuentaId: number; desde: string; hasta: string; saldoInicial: number; totalCargos: number; totalAbonos: number;
  saldoFinal: number; movimientos: Linea[];
}
export interface Transferir { origenId: number; destinoId: number; monto: number; descripcion: string }
export interface Transferencia extends Transferir { id: number; asientoId: number; creadaEl: string }
export interface Veredicto {
  decision: Decision; confianza: string; resumen: string; evidencias: { id: string; porque: string }[];
  politicas: string[]; intentoDeManipulacion: boolean;
}
export interface Alerta {
  id: number; motivo: string; situacion: Situacion; creadaEl: string; transferenciaId: number; origenId: number;
  origen: string; destinoId: number; destino: string; monto: number; descripcion: string; modelo: string | null;
  veredicto: Veredicto | null;
  sinVeredictoPorque: string | null; decision: Decision | null; decididaPor: string | null; comentario: string | null;
}
export interface Cuadre {
  debitos: number; creditos: number; asientosDescuadrados: number; saldosQueNoCoinciden: number; cuadra: boolean;
}

@Injectable({ providedIn: 'root' })
export class Api {
  private readonly http = inject(HttpClient);

  entrar = (alias: string, clave: string) => this.http.post<Sesion>('/api/sesiones', { alias, clave });
  cuentas = (despuesDe = 0) => this.http.get<Cuenta[]>('/api/cuentas', { params: { despuesDe, limite: 50 } });
  cuenta = (id: number) => this.http.get<Cuenta>(`/api/cuentas/${id}`);
  abrir = (moneda: Moneda) => this.http.post<Cuenta>('/api/cuentas', { moneda });
  depositar = (cuentaId: number, monto: number) =>
    this.http.post<unknown>('/api/depositos', { cuentaId, monto, descripcion: 'Depósito en caja' });
  estado = (id: number, desde: string, hasta: string) =>
    this.http.get<Estado>(`/api/cuentas/${id}/estado`, { params: { desde, hasta } });
  transferir = (pedido: Transferir, clave: string) =>
    this.http.post<Transferencia>('/api/transferencias', pedido, {
      headers: { 'Idempotency-Key': clave, 'X-Dispositivo': equipo() },
    });
  alertas = () => this.http.get<Alerta[]>('/api/alertas');
  decidir = (id: number, decision: Decision, comentario: string) =>
    this.http.post<Alerta>(`/api/alertas/${id}/decision`, { decision, comentario });
  cuadre = () => this.http.get<Cuadre>('/api/auditoria/cuadre');
}

/** Un número al azar que identifica este navegador, no a la persona. */
function equipo(): string {
  let id = localStorage.getItem('quipu.equipo');
  if (!id) localStorage.setItem('quipu.equipo', (id = crypto.randomUUID()));
  return id;
}

/** Un corte de red no dice si el pago se hizo: hay que poder repetirlo con la misma clave. */
export const seCortoLaRed = (e: unknown) => e instanceof HttpErrorResponse && (e.status === 0 || e.status >= 500);

export function explicar(e: unknown): string {
  if (!(e instanceof HttpErrorResponse)) return 'Ocurrió un error inesperado en esta página.';
  if (e.status === 0) return 'No hay conexión con el servidor.';
  if (e.status === 429) return 'Hiciste muchos pedidos seguidos. Espera un minuto.';
  if (e.status === 403) return 'Tu rol no permite hacer esto.';
  if (e.status === 400) return 'Revisa los datos: falta alguno o no es válido.';
  if (e.status >= 500) return 'El servidor no pudo responder. Vuelve a intentarlo.';
  return e.error?.detail ?? e.error?.title ?? 'El servidor rechazó el pedido.';
}
