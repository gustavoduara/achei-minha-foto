# 18. Front do fotógrafo: standalone com signals, sessão e proxy de desenvolvimento

- Situação: aceita
- Data: 2026-12-13

## Contexto

O painel precisa de login, formulários, envio de muitas fotos pelo celular e progresso em tempo real,
sobre a API que já existe (JWT curto e refresh token rotativo, ADR 12; SignalR, ADR 16).

## Decisão

- **Angular 22 com componentes standalone e signals** para o estado; serviços por assunto, sem
  biblioteca de estado. Rotas carregadas sob demanda.
- **Sessão:** o token de acesso fica só em memória; o refresh token fica no `localStorage` para a
  pessoa continuar logada ao recarregar. Um único pedido de renovação por vez (o refresh token é de
  uso único: duas renovações em paralelo derrubariam a sessão).
- **Mesma origem:** o navegador chama `/api` e `/hubs` no próprio endereço do front. Em
  desenvolvimento o servidor do Angular faz o proxy; em produção, o nginx. Assim não é preciso CORS.
- **Envio de fotos:** um arquivo por requisição, poucos em paralelo, para haver progresso,
  cancelamento e nova tentativa por arquivo, o que ajuda em rede móvel.
- **Testes:** Vitest (o executor padrão do Angular) e lint com angular-eslint.

## Alternativas descartadas

- **Token em cookie `HttpOnly`:** protege melhor contra XSS, mas exigiria mudar a API e tratar CSRF.
  O risco é reduzido pela política de conteúdo do nginx e pelo escape padrão do Angular; fica como
  melhoria possível.
- **NgRx:** o estado é pequeno para justificar.
- **Enviar o lote inteiro numa requisição:** uma queda de rede perderia tudo.

## Consequências

- Um XSS conseguiria ler o refresh token do `localStorage`; a rotação com detecção de reuso (ADR 12)
  limita o estrago.
- O limite de requisições da API passa a ver o IP do nginx: é preciso configurar
  `Proxy__Confiaveis` na produção (Fase 10).
