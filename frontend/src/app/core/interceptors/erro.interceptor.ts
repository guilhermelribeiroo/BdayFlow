import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { MessageService } from 'primeng/api';
import { catchError, throwError } from 'rxjs';
import { ProblemDetails } from '../models/api.models';
import { API_URL } from '../services/usuario.service';

/**
 * Tratamento centralizado de erros da API.
 * - 400/409 com `errors`: não exibe toast; o formulário mostra a mensagem junto ao campo.
 * - demais erros: toast (detalhe da API para 404/422; mensagem genérica para 5xx/rede).
 * A consulta de CEP é tratada pelo próprio serviço (resultado inline no formulário),
 * por isso não exibe toast nem para 404 nem para falha do provedor.
 */
export const erroInterceptor: HttpInterceptorFn = (req, next) => {
  const toast = inject(MessageService);
  return next(req).pipe(
    catchError((err: unknown) => {
      const ehConsultaCep = req.url.startsWith(`${API_URL}/ceps/`);
      if (err instanceof HttpErrorResponse && req.url.startsWith(API_URL) && !ehConsultaCep) {
        const p = err.error as ProblemDetails | null;
        const temErrosDeCampo = (err.status === 400 || err.status === 409) && !!p?.errors;
        if (!temErrosDeCampo) {
          const inesperado = err.status === 0 || err.status >= 500;
          toast.add({
            severity: inesperado ? 'error' : 'warn',
            summary: inesperado ? 'Erro inesperado' : (p?.title ?? 'Não foi possível concluir'),
            detail: inesperado
              ? err.status === 0 ? 'Não foi possível se comunicar com o servidor.' : 'Tente novamente em instantes.'
              : (p?.detail ?? 'Operação não permitida.'),
            life: 6000,
          });
        }
      }
      return throwError(() => err);
    }),
  );
};
