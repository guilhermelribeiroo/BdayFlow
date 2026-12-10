# BdayFlow — Frontend

Interface web do BdayFlow, feita com Angular 22 e PrimeNG 22. A aplicação consome a API REST em `/api/v1`.

## Requisitos

- Node.js 22.22.3+, 24.15.0+ ou 26+
- npm
- Backend disponível em `http://localhost:8080` para usar os dados da aplicação

## Executar localmente

Na pasta do projeto:

```bash
npm install
npm start
```

Abra `http://localhost:4200`. Durante o desenvolvimento, as chamadas `/api` são encaminhadas para `http://localhost:8080`
pela configuração em `proxy.conf.json`.

## Testes e build

```bash
npm test
npm run build
```

## Docker

```bash
docker build -t bdayflow-frontend .
```

A imagem usa Nginx para servir a aplicação e encaminhar `/api` para o serviço `api:8080` na rede Docker.
