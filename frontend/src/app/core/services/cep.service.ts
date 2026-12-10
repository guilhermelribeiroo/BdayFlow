import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, catchError, map, of, tap, timeout } from 'rxjs';
import { ResultadoCep, ViaCepResponse } from '../models/api.models';

export const VIACEP_URL = 'https://viacep.com.br/ws';

/**
 * Consulta de CEP na API pública ViaCEP.
 * Diferencia "CEP inexistente" de "falha de comunicação" e guarda em cache os resultados
 * conclusivos (ok / não encontrado) para evitar requisições repetidas ao mesmo CEP.
 * Falhas de comunicação não são cacheadas: o usuário pode tentar de novo.
 */
@Injectable({ providedIn: 'root' })
export class CepService {
  private readonly http = inject(HttpClient);
  private readonly cache = new Map<string, ResultadoCep>();

  buscar(cep: string): Observable<ResultadoCep> {
    const digitos = cep.replace(/\D/g, '');
    if (digitos.length !== 8) return of({ status: 'nao-encontrado' });

    const emCache = this.cache.get(digitos);
    if (emCache) return of(emCache);

    return this.http.get<ViaCepResponse>(`${VIACEP_URL}/${digitos}/json/`).pipe(
      timeout(8000),
      map((r): ResultadoCep =>
        r.erro
          ? { status: 'nao-encontrado' }
          : { status: 'ok', logradouro: r.logradouro ?? '', bairro: r.bairro ?? '', cidade: r.localidade ?? '', uf: r.uf ?? '' },
      ),
      // ViaCEP responde 400 para CEP malformado: tratamos como inexistente.
      catchError((e: unknown): Observable<ResultadoCep> =>
        of(e instanceof HttpErrorResponse && e.status === 400 ? { status: 'nao-encontrado' } : { status: 'erro' }),
      ),
      tap((r) => { if (r.status !== 'erro') this.cache.set(digitos, r); }),
    );
  }
}
