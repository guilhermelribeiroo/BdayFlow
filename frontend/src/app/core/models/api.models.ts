export type Genero = 'Masculino' | 'Feminino' | 'Outro' | 'PrefiroNaoInformar';
export type StatusNotificacao = 'Pendente' | 'Enviado' | 'Falha';

export interface EnderecoRequest {
  cep: string;
  logradouro: string;
  numero: string;
  complemento: string | null;
  bairro: string;
  cidade: string;
  uf: string;
  principal: boolean;
}

export interface Endereco extends EnderecoRequest {
  id: number;
  usuarioId: number;
}

export interface UsuarioRequest {
  nome: string;
  sobrenome: string;
  email: string;
  genero: Genero;
  dataNascimento: string; // yyyy-MM-dd
}

export interface CriarUsuarioRequest extends UsuarioRequest {
  enderecos: EnderecoRequest[];
}

export interface UsuarioResumo extends UsuarioRequest {
  id: number;
}

export interface Usuario extends UsuarioResumo {
  dataCadastro: string;
  dataAtualizacao: string;
  enderecos: Endereco[];
}

export interface UsuarioFiltro {
  nome?: string;
  email?: string;
  genero?: Genero | null;
  mesAniversario?: number | null;
  pagina: number;
  tamanhoPagina: number;
}

export interface PagedResult<T> {
  items: T[];
  pagina: number;
  tamanhoPagina: number;
  total: number;
}

export interface Notificacao {
  id: number;
  usuarioId: number;
  usuarioNome: string;
  email: string;
  ano: number;
  dataReferencia: string;
  status: StatusNotificacao;
  tentativas: number;
  dataEnvio: string | null;
  erro: string | null;
}

export interface NotificacaoFiltro {
  data?: string | null;
  status?: StatusNotificacao | null;
  pagina: number;
  tamanhoPagina: number;
}

/** Problem Details (RFC 9457) com extensão `errors` para validações. */
export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  errors?: Record<string, string[]>;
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
