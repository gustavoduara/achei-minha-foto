# 22. Exclusão, retenção e pedidos após a auditoria

**Status:** aceito

## Contexto

A auditoria final mostrou que apagar rostos, arquivos e registros em serviços diferentes deixava sobras
quando um deles falhava ou quando uma indexação corria ao mesmo tempo.

## Decisões

- **O registro sai por último.** Excluir foto ou rascunho apaga primeiro os rostos e os arquivos; se algo
  falhar, o fotógrafo repete. Alternativa descartada: uma tabela de exclusões pendentes, mais robusta e
  desproporcional ao tamanho do projeto.
- **Apagar duas vezes e conferir depois de indexar.** A indexação confere, após a chamada à IA, se a foto e a
  biometria ainda existem; a exclusão repete a chamada depois de gravar.
- **Evento encerrado perde os rostos** na execução seguinte da retenção: sem busca, eles não têm uso.
- **Depois de publicado, o prazo só diminui**, porque o convidado aceitou uma data.
- **Pedidos vencidos são conferidos por uma varredura**, e o `xmin` do PostgreSQL impede que cancelamento e
  confirmação simultâneos se sobrescrevam.

## Consequências

Com a IA fora do ar o fotógrafo não consegue excluir (recebe 503). Quem errou a data de um evento publicado
para menos não consegue adiá-la.
