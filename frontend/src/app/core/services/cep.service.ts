import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, catchError, map, of, timeout } from 'rxjs';
import { EnderecoPorCep, ResultadoCep } from '../models/api.models';
import { API_URL } from './usuario.service';

export const CEP_URL = `${API_URL}/ceps`;

/**
 * Consulta CEP no backend, que faz proxy para o ViaCEP com cache.
 * Diferencia "CEP inexistente" (404) de falha de comunicação (demais erros).
 * O cache conclusivo fica no servidor; falhas não são guardadas aqui.
 */
@Injectable({ providedIn: 'root' })
export class CepService {
  private readonly http = inject(HttpClient);

  buscar(cep: string): Observable<ResultadoCep> {
    const digitos = cep.replace(/\D/g, '');
    if (digitos.length !== 8) return of({ status: 'nao-encontrado' });

    return this.http.get<EnderecoPorCep>(`${CEP_URL}/${digitos}`).pipe(
      timeout(8000),
      map((r): ResultadoCep => ({
        status: 'ok',
        logradouro: r.logradouro ?? '',
        bairro: r.bairro ?? '',
        cidade: r.cidade ?? '',
        uf: r.uf ?? '',
      })),
      catchError((e: unknown): Observable<ResultadoCep> =>
        of(e instanceof HttpErrorResponse && e.status === 404 ? { status: 'nao-encontrado' } : { status: 'erro' }),
      ),
    );
  }
}
