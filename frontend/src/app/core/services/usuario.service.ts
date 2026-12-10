import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  CriarUsuarioRequest, Endereco, EnderecoRequest, PagedResult, Usuario, UsuarioFiltro, UsuarioRequest, UsuarioResumo,
} from '../models/api.models';

export const API_URL = '/api/v1';

@Injectable({ providedIn: 'root' })
export class UsuarioService {
  private readonly http = inject(HttpClient);
  private readonly base = `${API_URL}/usuarios`;

  listar(f: UsuarioFiltro): Observable<PagedResult<UsuarioResumo>> {
    let params = new HttpParams().set('pagina', f.pagina).set('tamanhoPagina', f.tamanhoPagina);
    if (f.nome?.trim()) params = params.set('nome', f.nome.trim());
    if (f.email?.trim()) params = params.set('email', f.email.trim());
    if (f.genero) params = params.set('genero', f.genero);
    if (f.mesAniversario) params = params.set('mesAniversario', f.mesAniversario);
    return this.http.get<PagedResult<UsuarioResumo>>(this.base, { params });
  }

  obter(id: number) { return this.http.get<Usuario>(`${this.base}/${id}`); }
  criar(r: CriarUsuarioRequest) { return this.http.post<Usuario>(this.base, r); }
  atualizar(id: number, r: UsuarioRequest) { return this.http.put<Usuario>(`${this.base}/${id}`, r); }
  remover(id: number) { return this.http.delete<void>(`${this.base}/${id}`); }

  adicionarEndereco(id: number, r: EnderecoRequest) {
    return this.http.post<Endereco>(`${this.base}/${id}/enderecos`, r);
  }
  atualizarEndereco(id: number, enderecoId: number, r: EnderecoRequest) {
    return this.http.put<Endereco>(`${this.base}/${id}/enderecos/${enderecoId}`, r);
  }
  removerEndereco(id: number, enderecoId: number) {
    return this.http.delete<void>(`${this.base}/${id}/enderecos/${enderecoId}`);
  }
}
