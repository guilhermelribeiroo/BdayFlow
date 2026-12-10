import { AbstractControl, FormGroup } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { ProblemDetails } from '../models/api.models';

/** Erros que a API devolve por campo (400 de validação ou 409 com `errors`). */
export function errosDeCampo(err: unknown): Record<string, string[]> | null {
  if (!(err instanceof HttpErrorResponse)) return null;
  const p = err.error as ProblemDetails | null;
  return p?.errors && Object.keys(p.errors).length ? p.errors : null;
}

/**
 * Aplica os erros da API nos controles do formulário.
 * `resolver` mapeia o nome do campo da API (ex.: "enderecos[0].cep") para um controle.
 * Retorna as mensagens que não encontraram controle correspondente.
 */
export function aplicarErrosApi(
  errors: Record<string, string[]>,
  resolver: (campo: string) => AbstractControl | null,
): string[] {
  const orfas: string[] = [];
  for (const [campo, msgs] of Object.entries(errors)) {
    const ctrl = resolver(campo);
    if (ctrl) {
      ctrl.setErrors({ servidor: msgs[0] });
      ctrl.markAsTouched();
    } else orfas.push(...msgs);
  }
  return orfas;
}

export const resolverPorNome = (form: FormGroup) => (campo: string) => form.get(campo);
