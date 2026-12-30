// Carga mixta: 80 % consultas de estado de cuenta y 20 % transferencias.
import http from 'k6/http';
import exec from 'k6/execution';
import { check } from 'k6';
import { Counter } from 'k6/metrics';

const API = __ENV.API || 'http://host.docker.internal:8020';
const hechas = new Counter('transferencias_hechas');

export const options = {
  scenarios: {
    mixta: { executor: 'constant-vus', vus: Number(__ENV.VUS || 20), duration: __ENV.DURACION || '40s' },
  },
  thresholds: {
    checks: ['rate==1'],
    'http_req_duration{ruta:estado}': ['p(95)<200'],
    'http_req_duration{ruta:transferencia}': ['p(95)<500'],
  },
  summaryTrendStats: ['med', 'p(95)', 'p(99)', 'max'],
};

export function setup() {
  const r = http.post(`${API}/api/sesiones`, JSON.stringify({ alias: 'ana', clave: __ENV.CLAVE }), {
    headers: { 'Content-Type': 'application/json' },
  });
  if (r.status !== 200) throw new Error(`No se pudo iniciar sesión: ${r.status}`);
  const token = r.json('token');
  const cuentas = http.get(`${API}/api/cuentas?limite=200`, { headers: { Authorization: `Bearer ${token}` } });
  return { token, cuentas: cuentas.json().map((c) => c.id) };
}

const alguna = (lista) => lista[Math.floor(Math.random() * lista.length)];

export default function ({ token, cuentas }) {
  const headers = { Authorization: `Bearer ${token}`, 'Content-Type': 'application/json' };
  if (Math.random() < 0.8) {
    const mes = 1 + Math.floor(Math.random() * 11);
    const mm = String(mes).padStart(2, '0');
    const r = http.get(`${API}/api/cuentas/${alguna(cuentas)}/estado?desde=2026-${mm}-01&hasta=2026-${mm}-28`, {
      headers, tags: { ruta: 'estado' },
    });
    check(r, { 'estado 200': (x) => x.status === 200 });
    return;
  }

  const origen = alguna(cuentas);
  const destino = alguna(cuentas.filter((c) => c !== origen));
  headers['Idempotency-Key'] = `k6-${Date.now()}-${exec.vu.idInTest}-${exec.vu.iterationInScenario}`;
  const r = http.post(`${API}/api/transferencias`,
    JSON.stringify({ origenId: origen, destinoId: destino, monto: 1.25, descripcion: 'Carga' }),
    { headers, tags: { ruta: 'transferencia' } });
  if (check(r, { 'transferencia 201': (x) => x.status === 201 })) hechas.add(1);
}
