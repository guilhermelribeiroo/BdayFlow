import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { NotificacaoFiltro, PagedResultNotificacoes } from '../models/api.models';
import type { ApiPaths } from '../models/api.generated';

const notificacoesPath: Extract<keyof ApiPaths, '/api/v1/notificacoes'> = '/api/v1/notificacoes';
const execucoesPath: Extract<keyof ApiPaths, '/api/v1/rotinas/aniversariantes/execucoes'> =
  '/api/v1/rotinas/aniversariantes/execucoes';

@Injectable({ providedIn: 'root' })
export class NotificacaoService {
  private readonly http = inject(HttpClient);

  listar(f: NotificacaoFiltro) {
    let params = new HttpParams().set('pagina', f.pagina).set('tamanhoPagina', f.tamanhoPagina);
    if (f.data) params = params.set('data', f.data);
    if (f.status) params = params.set('status', f.status);
    return this.http.get<PagedResultNotificacoes>(notificacoesPath, { params });
  }

  /** Executa a rotina sob demanda (202 Accepted). Sem data = hoje. */
  executarRotina(data?: string) {
    return this.http.post<unknown>(execucoesPath, data ? { data } : {});
  }
}
