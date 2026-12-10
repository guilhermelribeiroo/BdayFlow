import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Notificacao, NotificacaoFiltro, PagedResult } from '../models/api.models';
import { API_URL } from './usuario.service';

@Injectable({ providedIn: 'root' })
export class NotificacaoService {
  private readonly http = inject(HttpClient);

  listar(f: NotificacaoFiltro) {
    let params = new HttpParams().set('pagina', f.pagina).set('tamanhoPagina', f.tamanhoPagina);
    if (f.data) params = params.set('data', f.data);
    if (f.status) params = params.set('status', f.status);
    return this.http.get<PagedResult<Notificacao>>(`${API_URL}/notificacoes`, { params });
  }

  /** Executa a rotina sob demanda (202 Accepted). Sem data = hoje. */
  executarRotina(data?: string) {
    return this.http.post<unknown>(`${API_URL}/rotinas/aniversariantes/execucoes`, data ? { data } : {});
  }
}
