import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { Api, explicar } from '../api';
import { SesionActual } from '../sesion';

@Component({
  selector: 'app-entrar',
  imports: [FormsModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="pantalla">
      <h1>Quipu, un libro contable que no se puede reescribir</h1>
      <p>Es una demostración con dinero inventado. Elige quién quieres ser:</p>
      <div class="quien" role="group" aria-label="Usuarios de demostración">
        @for (u of usuarios; track u.alias) {
          <button type="button" class="segundo" [attr.aria-pressed]="alias() === u.alias" (click)="alias.set(u.alias)">
            <strong>{{ u.nombre }}</strong><span>{{ u.hace }}</span>
          </button>
        }
      </div>
      <form (ngSubmit)="entrar()">
        <label>Usuario
          <input name="alias" autocomplete="username" required maxlength="60" [(ngModel)]="alias" />
        </label>
        <label>Contraseña
          <input name="clave" type="password" autocomplete="current-password" required maxlength="200" [(ngModel)]="clave" />
        </label>
        <button [disabled]="ocupado() || !alias() || !clave()">Entrar</button>
        <p class="error" role="alert">{{ error() }}</p>
      </form>
    </div>
  `,
  styles: `
    .pantalla { max-width: 44rem; }
    .quien { display: grid; grid-template-columns: repeat(auto-fit, minmax(9.5rem, 1fr)); gap: 0.6rem; }
    .quien button { display: grid; align-content: start; text-align: left; font-weight: 400; }
    .quien button[aria-pressed='true'] { background: var(--anil); color: #fff; }
    form { display: grid; gap: 1rem; max-width: 22rem; }
  `,
})
export class Entrar {
  private readonly api = inject(Api);
  private readonly sesion = inject(SesionActual);
  private readonly rutas = inject(Router);

  protected readonly usuarios = [
    { alias: 'ana', nombre: 'Ana', hace: 'Clienta: transfiere' },
    { alias: 'luis', nombre: 'Luis', hace: 'Cliente: recibe' },
    { alias: 'olga', nombre: 'Olga', hace: 'Operadora: deposita y revisa alertas' },
    { alias: 'adela', nombre: 'Adela', hace: 'Auditora: comprueba el libro' },
  ];
  protected readonly alias = signal('ana');
  protected readonly clave = signal('');
  protected readonly error = signal('');
  protected readonly ocupado = signal(false);

  protected entrar() {
    this.ocupado.set(true);
    this.error.set('');
    this.api.entrar(this.alias(), this.clave()).subscribe({
      next: (s) => {
        this.sesion.guardar(s);
        this.rutas.navigateByUrl('/cuentas');
      },
      error: (e) => {
        this.error.set(explicar(e));
        this.ocupado.set(false);
      },
    });
  }
}
