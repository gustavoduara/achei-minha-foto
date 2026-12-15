# 20. Pedido sem conta, confirmação pelo provedor e entrega por link expirável

- Situação: aceita
- Data: 2026-12-16

## Contexto

O convidado compra sem ter conta. O dinheiro e a liberação das fotos em alta dependem de uma
confirmação que vem de fora (webhook), que pode ser forjada, repetida ou chegar fora de ordem.
O gateway já é uma interface (ADR 9).

## Decisão

- **Preço só no servidor.** O pedido recebe apenas os ids das fotos e o e-mail; o valor vem do evento
  no momento da compra e fica gravado em cada item. Só entram fotos indexadas do próprio evento, e a
  compra exige o comprovante de consentimento ativo (ADR 17), o que amarra a compra ao fluxo da busca.
- **Acesso ao pedido por token**, no mesmo formato do comprovante (`id.segredo`, só o hash no banco),
  devolvido uma única vez. O link do pedido leva o token no fragmento (`#`), que o navegador não envia
  ao servidor nem aos logs. Quem perde o link perde o acesso: sem envio de e-mail nesta fase, o
  e-mail fica gravado para uma entrega futura.
- **Webhook não é confiável por si só.** (1) A assinatura é validada com HMAC-SHA256 e comparação em
  tempo constante; assinatura inválida dá 401. (2) O corpo só informa *qual* pagamento mudou: o status
  e o valor são lidos de novo **no provedor**. (3) O pedido só é pago se o provedor diz aprovado **e**
  o valor pago é igual ao total. (4) Confirmar é idempotente: repetição não muda a data nem duplica
  auditoria. Notificação de pagamento desconhecido recebe 200, para o provedor não repetir sem fim.
- **Provedor simulado por padrão** (roda sem conta e no CI), com o mesmo caminho do real: a cobrança
  mora numa tabela, a "aprovação" assina e entrega um webhook como o provedor faria. O botão de
  simular só existe com o provedor simulado, e a API se recusa a subir em produção com ele, a menos
  que `Pagamento:PermitirSimuladoEmProducao` seja ligado de propósito (uma demonstração).
- **Mercado Pago (sandbox)** em adaptador próprio, com `X-Idempotency-Key` igual ao id do pedido para
  que repetir a criação não gere duas cobranças. **Não foi validado contra o sandbox real:** depende
  de credenciais de teste do dono do projeto; os testes usam respostas simuladas.
- **Entrega:** com o pedido pago, cada foto ganha uma URL temporária do original (10 minutos),
  gerada a cada consulta. O original nunca tem URL pública.
- **Expiração:** a cobrança Pix vale 30 minutos. Ao consultar um pedido vencido e ainda aberto, a API
  pergunta ao provedor uma última vez (pagamento tardio) e, se não foi pago, cancela.
- **Relatório de vendas** só com pedidos pagos, com o e-mail do comprador mascarado.

## Alternativas descartadas

- **Confiar no corpo do webhook:** qualquer pessoa que descobrisse a URL liberaria fotos de graça.
- **Conta obrigatória para comprar:** atrito alto para quem só quer as próprias fotos.
- **Fila para o webhook:** o trabalho é uma consulta e uma gravação; o provedor já repete em falha.

## Consequências

- Sem e-mail, o link do pedido precisa ser guardado pelo comprador; a tela avisa isso.
- Um pagamento aprovado por valor diferente do total fica sem liberar e é registrado em log para
  conferência manual.
- Pedidos pagos impedem a exclusão da foto pelo fotógrafo (já existia a regra de 409).
