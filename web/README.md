# Front-end (Angular)

Painel do fotógrafo e página pública do convidado (`/e/{código}`). As decisões estão no [ADR 18](../docs/adr/0018-front-do-fotografo.md) e [ADR 19](../docs/adr/0019-front-publico.md).

## Rodar

Com o ambiente todo (`docker compose up -d --build` na raiz), o painel fica em <http://localhost:8088>.

Para desenvolver com recarga automática, deixe a API de pé e rode:

```bash
cd web
npm ci
npm start          # http://localhost:4200, com proxy para a API em localhost:5080
```

As miniaturas vêm direto do MinIO. No desenvolvimento com `npm start` não há política de conteúdo;
no contêiner, a origem permitida é `ARQUIVOS_ORIGEM` (ver `compose.yaml`).

### Conta de teste local

Só para o ambiente da sua máquina: crie em **Criar conta** com `fotografa@exemplo.test` e a senha
`senha-de-exemplo-123`.

### Página do convidado

Publique um evento no painel e abra o link `/e/{código}` (ou o QR code) em uma aba sem login. O
comprovante do consentimento fica só na aba; fechar a aba e abrir de novo pede o aceite outra vez.
Para testar no celular, o endereço do MinIO (`Armazenamento__EndpointPublico` e `ARQUIVOS_ORIGEM`)
precisa apontar para o IP do computador, senão as miniaturas não carregam.

## Conferir

```bash
npm run lint
npx prettier --check "src/**/*.{ts,html,scss}"
npm test -- --watch=false
npm run build
```

Os testes de ponta a ponta (`npm run e2e`) precisam do ambiente no ar; veja [docs/QUALIDADE.md](../docs/QUALIDADE.md).

## Organização

| Pasta | Conteúdo |
| --- | --- |
| `src/app/core` | contratos e chamadas da API, sessão (token, renovação, guards) e tradução de erros |
| `src/app/features` | telas: conta, eventos (lista, formulário, detalhe, envio, fotos, progresso), vendas e `publico` (página do convidado e página do pedido com Pix e downloads) |
| `src/app/shared` | o que mais de uma tela usa |
| `nginx` | configuração do contêiner de produção |
