# 17. LGPD: consentimento por evento, busca isolada e exclusão dos rostos

- Situação: aceita
- Data: 2026-12-11

## Contexto

A selfie e os embeddings dos rostos são dados biométricos, dado pessoal sensível pela LGPD (art. 5º, II
e art. 11). O convidado não tem conta: chega por um link ou QR code do evento. Precisamos provar que
só se busca com consentimento, que a busca não vaza entre eventos e que os rostos somem quando a
finalidade acaba.

## Decisão

- **Consentimento por evento, antes da selfie.** O convidado aceita o termo e a API grava versão do
  termo, finalidade e data. A resposta traz um *comprovante* `id.segredo`; só o hash SHA-256 do segredo
  fica no banco. O comprovante vai no cabeçalho `X-Consentimento` e é a única prova de que a pessoa
  consentiu: sem ele, ou com ele revogado, ou de outro evento, a busca responde `403`.
- **Busca pública isolada.** `POST /api/publico/eventos/{codigo}/busca` identifica o evento pelo código
  de acesso de 8 caracteres. Código inexistente, evento não publicado e evento com biometria já
  apagada respondem todos `404`, para não revelar o que existe. O `eventoId` enviado à IA vem do banco,
  nunca do cliente, e as fotos devolvidas são conferidas contra o evento.
- **A selfie nunca é gravada.** Fica só em memória, vai para a IA e é descartada. Nem a API nem a IA
  a registram em log. A resposta traz apenas versões com marca d'água (ADR 14).
- **Retenção.** Cada evento tem `DiasRetencao` (padrão 30, máximo 180) contados da data do evento.
  Um job horário apaga os rostos dos eventos vencidos na IA, marca `BiometriaExcluidaEm` e grava a
  auditoria. A busca fecha nesse momento. As fotos com marca d'água continuam à venda.
- **Auditoria sem dado pessoal.** A tabela `auditoria_lgpd` guarda tipo, evento, quando e quantos
  registros, nunca nomes, selfies ou embeddings. É só de inserção.
- **Direitos do titular.**
  - *Revogar:* `DELETE /api/publico/consentimentos` com o comprovante; a busca passa a ser negada.
  - *Pedir exclusão:* `POST /api/publico/eventos/{codigo}/exclusao` com o comprovante e uma selfie.
    A IA remove só os rostos semelhantes aos da selfie, preservando os demais rostos da mesma foto, e
    o consentimento é revogado. Como o reconhecimento é probabilístico, usamos o mesmo limiar da busca.
- **Segurança de borda.** Limite de requisições por IP (política mais estrita nas rotas públicas e de
  login), cabeçalhos de segurança, CORS com lista explícita de origens (vazia por padrão) e
  `Cache-Control: no-store` nas respostas da busca.

## Alternativas descartadas

- **Consentimento só no navegador:** não prova nada ao titular nem à autoridade, e não protege a API.
- **Guardar a selfie para auditar:** aumentaria o risco sem necessidade; a auditoria registra o fato,
  não o dado.
- **Apagar a foto inteira no pedido do titular:** apagaria rostos de terceiros da busca.

## Consequências

- O comprovante é um segredo do convidado: se for perdido, ele não consegue revogar por conta própria
  (precisa pedir ao fotógrafo). Aceitável para uma pessoa sem conta.
- Esta decisão cobre o código; o texto jurídico definitivo é responsabilidade de um profissional
  (`docs/LGPD.md` traz um rascunho técnico).
