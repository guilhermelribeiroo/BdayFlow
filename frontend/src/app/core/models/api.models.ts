import type { ApiPaths, ApiSchemas } from './api.generated';

/**
 * Tipos do contrato da API derivados do documento OpenAPI gerado
 * (api.generated.ts, a partir de openapi/v1.json) — não redeclará-los à mão.
 * Regenerar com `npm run generate:api` (ou --url com a API no ar) quando o
 * contrato mudar; o teste ContratoOpenApiTests quebra se houver divergência.
 */
export type Genero = ApiSchemas['Genero'];
export type StatusNotificacao = ApiSchemas['StatusNotificacao'];

export type EnderecoRequest = ApiSchemas['CriarEnderecoRequest'];
export type Endereco = ApiSchemas['EnderecoResponse'];

export type UsuarioRequest = ApiSchemas['AtualizarUsuarioRequest'];
export type CriarUsuarioRequest = ApiSchemas['CriarUsuarioRequest'];
export type UsuarioResumo = ApiSchemas['UsuarioResumo'];
export type Usuario = ApiSchemas['UsuarioResponse'];

export type Notificacao = ApiSchemas['NotificacaoResponse'];

/** ProblemDetails com `errors` (a API usa ValidationProblemDetails em todo 4xx de validação). */
export type ProblemDetails = ApiSchemas['ValidationProblemDetails'];

export type PagedResultUsuarios = ApiSchemas['PagedResultOfUsuarioResumo'];
export type PagedResultNotificacoes = ApiSchemas['PagedResultOfNotificacaoResponse'];

type QueryUsuarios = ApiPaths['/api/v1/usuarios']['get']['parameters']['query'];

export interface UsuarioFiltro {
  nome?: QueryUsuarios['nome'];
  email?: QueryUsuarios['email'];
  genero?: Genero | null;
  mesAniversario?: QueryUsuarios['mesAniversario'] | null;
  pagina: number;
  tamanhoPagina: number;
}

type QueryNotificacoes = ApiPaths['/api/v1/notificacoes']['get']['parameters']['query'];

export interface NotificacaoFiltro {
  data?: QueryNotificacoes['data'] | null;
  status?: StatusNotificacao | null;
  pagina: number;
  tamanhoPagina: number;
}

export interface ViaCepResponse {
  cep?: string;
  logradouro?: string;
  bairro?: string;
  localidade?: string;
  uf?: string;
  erro?: boolean | string;
}

export type ResultadoCep =
  | { status: 'ok'; logradouro: string; bairro: string; cidade: string; uf: string }
  | { status: 'nao-encontrado' }
  | { status: 'erro' };
