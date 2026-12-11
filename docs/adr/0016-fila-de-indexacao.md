# 16. Fila de indexação: retentativas com espera, DLQ e varredura de recuperação

- Situação: aceita
- Data: 2026-12-11

## Contexto

Depois do upload, cada foto precisa ser indexada pelo serviço de IA. Isso é lento, o serviço pode
estar fora do ar e a API pode reiniciar no meio do caminho. O requisito é que nenhuma foto se perca.

## Decisão

- **O banco é a fonte da verdade.** A foto nasce `Pendente`. A fila só diz "processe esta foto";
  quem decide o que falta fazer é o estado da foto.
- **Fila principal** (`indexacao.fotos`) com mensagens persistentes e confirmação do consumidor
  (`ack` só depois de tratar a mensagem). A publicação usa confirmação do broker.
- **Retentativas com espera crescente** por filas de espera com TTL (5 s, 30 s, 2 min). Quando o TTL
  vence, a mensagem volta sozinha para a fila principal. O número da tentativa vai num cabeçalho.
- **Dead-letter queue** (`indexacao.mortas`) depois de 4 tentativas, ou na hora para erros que
  repetir não resolve (imagem inválida). A foto passa a `Falhou`, com o motivo registrado.
- **Consumidor idempotente.** Foto já indexada ou excluída é ignorada; indexar de novo no serviço
  de IA substitui os rostos, então processar duas vezes dá o mesmo resultado.
- **Varredura de recuperação** a cada minuto: fotos `Pendente` há mais de 1 minuto (a publicação
  falhou) ou `Processando` há mais de 10 minutos (a API caiu no meio) voltam para a fila.
  Isso evita o padrão outbox, que exigiria uma tabela e um publicador a mais.
- **Reprocessamento**: o fotógrafo reenfileira uma foto `Falhou`, ou todas as do evento.

## Consequências

- Mesmo com a fila perdida (broker reiniciado sem volume), a varredura reenfileira as fotos.
- Mensagens duplicadas são possíveis (a varredura pode publicar uma foto que já está na fila);
  a idempotência torna isso inofensivo.
- A espera usa filas auxiliares em vez do plugin de mensagens atrasadas, que não vem no RabbitMQ
  padrão.
- A ordem de processamento não é garantida; ninguém depende dela.
- O progresso por SignalR é uma conveniência: se o navegador perder uma notificação, a listagem
  de fotos mostra o estado correto.
