import { HttpInterceptorFn, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { Rol, Sesion } from './api';

const LLAVE = 'quipu.sesion';

@Injectable({ providedIn: 'root' })
export class SesionActual {
  readonly datos = signal<Sesion | null>(leer());

  guardar(sesion: Sesion | null) {
    if (sesion) sessionStorage.setItem(LLAVE, JSON.stringify(sesion));
    else sessionStorage.removeItem(LLAVE);
    this.datos.set(sesion);
  }
}

function leer(): Sesion | null {
  try {
    const s: Sesion | null = JSON.parse(sessionStorage.getItem(LLAVE) ?? 'null');
    return s && Date.parse(s.venceEl) > Date.now() ? s : null;
  } catch {
    return null;
  }
}

export const conSesion: HttpInterceptorFn = (pedido, seguir) => {
  const sesion = inject(SesionActual);
  const rutas = inject(Router);
  const token = sesion.datos()?.token;
  if (!token) return seguir(pedido);
  return seguir(pedido.clone({ setHeaders: { Authorization: `Bearer ${token}` } })).pipe(
    catchError((e: HttpErrorResponse) => {
      if (e.status === 401) {
        sesion.guardar(null);
        rutas.navigateByUrl('/entrar');
      }
      return throwError(() => e);
    }),
  );
};

/** Solo decide qué mostrar. Quien protege los datos es la API. */
export const soloPara = (...roles: Rol[]): CanActivateFn => () => {
  const rol = inject(SesionActual).datos()?.rol;
  const rutas = inject(Router);
  if (!rol) return rutas.parseUrl('/entrar');
  return roles.length === 0 || roles.includes(rol) || rutas.parseUrl('/cuentas');
};
