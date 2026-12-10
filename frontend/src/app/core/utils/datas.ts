/** Converte Date local em 'yyyy-MM-dd' sem deslocamento de fuso. */
export function toIsoDate(d: Date): string {
  const p = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}`;
}

/** Converte 'yyyy-MM-dd' em Date local (meia-noite). */
export function fromIsoDate(s: string): Date {
  const [y, m, d] = s.split('-').map(Number);
  return new Date(y, m - 1, d);
}

export function formatarData(s: string | null): string {
  if (!s) return '—';
  const [y, m, d] = s.substring(0, 10).split('-');
  return `${d}/${m}/${y}`;
}

export const somenteDigitos = (v: string | null | undefined) => (v ?? '').replace(/\D/g, '');

export function formatarCep(v: string): string {
  const d = somenteDigitos(v);
  return d.length === 8 ? `${d.slice(0, 5)}-${d.slice(5)}` : d;
}
