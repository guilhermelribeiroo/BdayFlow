// GERADO por scripts/generate-api-types.mjs a partir de openapi/v1.json — NÃO EDITAR À MÃO.
// Para regenerar: API no ar -> node scripts/generate-api-types.mjs --url http://localhost:8080/openapi/v1.json
// (atualiza o snapshot e este arquivo); ou, com o snapshot já atualizado, npm run generate:api.

export interface ApiSchemas {
  "AtualizarUsuarioRequest": {
    "nome": null | string;
    "sobrenome": null | string;
    "email": null | string;
    "genero": ApiSchemas["Genero"] | null;
    "dataNascimento": null | string;
  };
  "CriarEnderecoRequest": {
    "cep": null | string;
    "logradouro": null | string;
    "numero": null | string;
    "complemento": null | string;
    "bairro": null | string;
    "cidade": null | string;
    "uf": null | string;
    "principal": boolean;
  };
  "CriarUsuarioRequest": {
    "nome": null | string;
    "sobrenome": null | string;
    "email": null | string;
    "genero": ApiSchemas["Genero"] | null;
    "dataNascimento": null | string;
    "enderecos": null | Array<ApiSchemas["CriarEnderecoRequest"]>;
  };
  "EnderecoPorCepResponse": {
    "cep": string;
    "logradouro": string;
    "bairro": string;
    "cidade": string;
    "uf": string;
  };
  "EnderecoResponse": {
    "id": number;
    "usuarioId": number;
    "cep": string;
    "logradouro": string;
    "numero": string;
    "complemento": null | string;
    "bairro": string;
    "cidade": string;
    "uf": string;
    "principal": boolean;
  };
  "ExecutarRotinaRequest": {
    "data": null | string;
  };
  "ExecutarRotinaResponse": {
    "dataReferencia": string;
  };
  "Genero": "Masculino" | "Feminino" | "Outro" | "PrefiroNaoInformar";
  "NotificacaoResponse": {
    "id": number;
    "usuarioId": number;
    "usuarioNome": string;
    "email": string;
    "ano": number;
    "dataReferencia": string;
    "status": ApiSchemas["StatusNotificacao"];
    "tentativas": number;
    "dataEnvio": null | string;
    "erro": null | string;
  };
  "PagedResultOfNotificacaoResponse": {
    "items": Array<ApiSchemas["NotificacaoResponse"]>;
    "pagina": number;
    "tamanhoPagina": number;
    "total": number;
  };
  "PagedResultOfUsuarioResumo": {
    "items": Array<ApiSchemas["UsuarioResumo"]>;
    "pagina": number;
    "tamanhoPagina": number;
    "total": number;
  };
  "ProblemDetails": {
    "type"?: null | string;
    "title"?: null | string;
    "status"?: number | null;
    "detail"?: null | string;
    "instance"?: null | string;
  };
  "StatusNotificacao": "Pendente" | "Enviado" | "Falha";
  "UsuarioResponse": {
    "id": number;
    "nome": string;
    "sobrenome": string;
    "email": string;
    "genero": ApiSchemas["Genero"];
    "dataNascimento": string;
    "dataCadastro": string;
    "dataAtualizacao": string;
    "enderecos": Array<ApiSchemas["EnderecoResponse"]>;
  };
  "UsuarioResumo": {
    "id": number;
    "nome": string;
    "sobrenome": string;
    "email": string;
    "genero": ApiSchemas["Genero"];
    "dataNascimento": string;
  };
  "ValidationProblemDetails": {
    "type"?: null | string;
    "title"?: null | string;
    "status"?: number | null;
    "detail"?: null | string;
    "instance"?: null | string;
    "errors"?: Record<string, Array<string>>;
  };
}

export interface ApiPaths {
  "/api/v1/ceps/{cep}": {
    "get": {
      parameters: {
        query: Record<never, never>;
        path: {
          "cep": string;
        };
      };
    };
  };
  "/api/v1/notificacoes": {
    "get": {
      parameters: {
        query: {
          "data"?: string;
          "status"?: ApiSchemas["StatusNotificacao"];
          "pagina"?: number;
          "tamanhoPagina"?: number;
        };
        path: Record<never, never>;
      };
    };
  };
  "/api/v1/rotinas/aniversariantes/execucoes": {
    "post": {
      parameters: {
        query: Record<never, never>;
        path: Record<never, never>;
      };
    };
  };
  "/api/v1/usuarios": {
    "get": {
      parameters: {
        query: {
          "nome"?: string;
          "email"?: string;
          "genero"?: ApiSchemas["Genero"];
          "mesAniversario"?: number;
          "pagina"?: number;
          "tamanhoPagina"?: number;
        };
        path: Record<never, never>;
      };
    };
    "post": {
      parameters: {
        query: Record<never, never>;
        path: Record<never, never>;
      };
    };
  };
  "/api/v1/usuarios/{id}": {
    "delete": {
      parameters: {
        query: Record<never, never>;
        path: {
          "id": number;
        };
      };
    };
    "get": {
      parameters: {
        query: Record<never, never>;
        path: {
          "id": number;
        };
      };
    };
    "put": {
      parameters: {
        query: Record<never, never>;
        path: {
          "id": number;
        };
      };
    };
  };
  "/api/v1/usuarios/{id}/enderecos": {
    "post": {
      parameters: {
        query: Record<never, never>;
        path: {
          "id": number;
        };
      };
    };
  };
  "/api/v1/usuarios/{id}/enderecos/{enderecoId}": {
    "delete": {
      parameters: {
        query: Record<never, never>;
        path: {
          "id": number;
          "enderecoId": number;
        };
      };
    };
    "put": {
      parameters: {
        query: Record<never, never>;
        path: {
          "id": number;
          "enderecoId": number;
        };
      };
    };
  };
}
