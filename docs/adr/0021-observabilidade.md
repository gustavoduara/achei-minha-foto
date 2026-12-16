# 21. Correlation id próprio, logs em JSON e OpenTelemetry opcional

Data: 2026-12-16

## Situação

Um envio de foto atravessa a API, a fila e o serviço de IA. Sem um identificador comum, juntar as linhas de log
de uma mesma operação depende de adivinhar pelo horário e pelo id da foto.

## Decisão

- Cada requisição ganha um `X-Correlation-Id`. O valor recebido só é aproveitado se tiver de 8 a 64 caracteres
  entre letras, números, `.`, `_` e `-`; fora disso a API gera outro, para ninguém injetar texto nos logs. A
  resposta devolve o id usado.
- O id segue nas propriedades da mensagem do RabbitMQ (inclusive nas retentativas) e no cabeçalho das chamadas
  ao serviço de IA.
- A API e o serviço de IA escrevem uma linha JSON por evento, com o id. Os logs continuam sem dado pessoal:
  nada de selfie, e-mail, comprovante ou token.
- Liveness (`/saude/viva`) não olha dependências. Readiness (`/saude/pronta`) falha sem banco ou armazenamento;
  fila e IA fora do ar marcam `Degraded`, porque o resto continua funcionando.
- Traces e métricas com OpenTelemetry, exportados por OTLP **somente** quando `OTEL_EXPORTER_OTLP_ENDPOINT`
  está definido. Sem coletor configurado nada é enviado e o ambiente não ganha contêineres obrigatórios.

## Alternativas descartadas

- Usar só o `trace_id` do OpenTelemetry: exigiria instrumentar o Python e a fila antes de qualquer ganho, e o
  id deixaria de existir para quem não roda um coletor.
- Subir Jaeger, Prometheus e Grafana no compose: pesa no ambiente de quem só quer rodar o projeto.
