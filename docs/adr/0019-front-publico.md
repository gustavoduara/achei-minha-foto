# 19. Front público: sem conta, comprovante guardado no aparelho e selfie só em memória

- Situação: aceita
- Data: 2026-12-15

## Contexto

O convidado chega pelo celular, sem conta, a partir de um QR code ou link. A API já exige o
consentimento por evento e devolve um comprovante que só aparece uma vez (ADR 17).

## Decisão

- **Mesmo aplicativo Angular do painel**, em rotas públicas carregadas sob demanda (`/e/:codigo`).
  Quem não entra no painel não baixa o código dele.
- **Rota pública de dados do evento** (`GET /api/publico/eventos/{codigo}`): nome, data, local,
  versão e texto do termo e data de fim da guarda dos rostos. Mostra ao convidado a que evento está
  aderindo antes do aceite. Rascunho, encerrado, inexistente e biometria apagada continuam dando o
  mesmo `404` (ADR 17).
- **Comprovante no `sessionStorage`**, por evento: some ao fechar a aba, o que limita o tempo em que
  fica exposto. Para revogar depois, a pessoa usa a mesma aba. Quem perde o comprovante aceita de novo
  (novo registro) e pode pedir a exclusão pela selfie, que não depende dele ativo.
- **Selfie por `<input type="file" capture="user">`:** abre a câmera nativa no celular e o seletor de
  arquivos no computador, sem pedir permissão de câmera ao navegador. A foto não é guardada: antes de
  enviar é reduzida no próprio aparelho (lado maior de 1280 px) e fica só na memória da aba, para que
  o pedido de exclusão possa usá-la. É descartada ao trocar de selfie, revogar, apagar ou sair.
- **Sem cache e sem rastreio:** nenhuma biblioteca de métricas, nenhuma fonte ou imagem de terceiros.
- **Aviso de que a busca compara rostos** antes do aceite, com o texto do termo na íntegra.

## Alternativas descartadas

- **Pré-visualização ao vivo com `getUserMedia`:** exigiria liberar a câmera na política de
  permissões e trataria mais casos de erro (permissão negada, câmera em uso), sem ganho para o objetivo.
- **`localStorage` para o comprovante:** ficaria no aparelho (muitas vezes compartilhado) por tempo
  indeterminado.
- **Aplicativo separado para o convidado:** duplicaria tema, sessão e build sem necessidade.

## Consequências

- Fechar a aba perde o comprovante; o texto da tela explica e oferece o pedido de exclusão pela selfie.
- O painel e a página pública saem do mesmo contêiner nginx.
