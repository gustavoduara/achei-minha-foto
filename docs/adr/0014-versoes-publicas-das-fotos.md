# 14. Versões públicas sempre com marca d'água e sem metadados

- Situação: aceita
- Data: 2026-12-04

## Contexto

Convidados veem as fotos antes de pagar, e os arquivos da câmera podem carregar localização e dados do equipamento.

## Decisão

Gerar no envio uma miniatura (400 px) e uma visualização (1600 px), ambas com marca d'água, sem metadados, em sRGB e já na orientação correta. O original é guardado exatamente como chegou. Todo acesso usa URL assinada válida por 10 minutos.

## Consequências

- Nenhuma versão sem marca d'água é entregue antes da compra.
- O comprador recebe o original com os metadados do fotógrafo, inclusive a localização, se houver.
- A marca d'água dificulta o reaproveitamento, mas não o impede.
- O processamento acontece durante o envio, o que deixa lotes grandes mais demorados.
- Quem tiver uma URL assinada acessa o arquivo até ela expirar.
