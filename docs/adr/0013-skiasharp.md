# 13. SkiaSharp para o tratamento de imagens

- Situação: aceita
- Data: 2026-12-04

## Contexto

É preciso redimensionar, corrigir a orientação e desenhar uma marca d'água no Windows e em contêineres Linux, com uma biblioteca de uso livre.

## Decisão

Usar SkiaSharp (licença MIT). A imagem de contêiner instala fontes, e o processamento falha se nenhuma fonte desenhar o texto.

## Consequências

Há bibliotecas nativas por plataforma. HEIC, comum em celulares, não é aceito: o fotógrafo precisa exportar em JPEG, PNG ou WebP.
