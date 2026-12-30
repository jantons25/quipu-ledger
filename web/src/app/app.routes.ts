import { Routes } from '@angular/router';
import { soloPara } from './sesion';

export const routes: Routes = [
  { path: 'entrar', title: 'Entrar', loadComponent: () => import('./pantallas/entrar').then((m) => m.Entrar) },
  {
    path: 'cuentas', title: 'Cuentas', canActivate: [soloPara()],
    loadComponent: () => import('./pantallas/cuentas').then((m) => m.Cuentas),
  },
  {
    path: 'cuentas/:id', title: 'Movimientos', canActivate: [soloPara()],
    loadComponent: () => import('./pantallas/movimientos').then((m) => m.Movimientos),
  },
  {
    path: 'transferir', title: 'Transferir', canActivate: [soloPara('Cliente')],
    loadComponent: () => import('./pantallas/transferir').then((m) => m.Transferir),
  },
  {
    path: 'alertas', title: 'Alertas', canActivate: [soloPara('Operador', 'Auditor')],
    loadComponent: () => import('./pantallas/alertas').then((m) => m.Alertas),
  },
  { path: '**', redirectTo: 'cuentas' },
];
