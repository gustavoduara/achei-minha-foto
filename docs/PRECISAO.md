# Precisão do reconhecimento facial

Este documento mostra **o que foi medido, com que dados e o que os números não provam**.
Os resultados abaixo saem de um script que qualquer pessoa pode rodar de novo.

## Como medir

```powershell
cd ai-service
python scripts/baixar_modelo.py            # modelo buffalo_l (289 MB, fora do git)
python avaliacao/baixar_imagens.py         # 30 imagens públicas (10 MB, fora do git)
python -m avaliacao.avaliar --saida resultado.md
```

O script usa o mesmo motor da API (`MotorInsightFace`) e a mesma regra de busca: de cada
foto da galeria vale o rosto mais parecido com a consulta, pela similaridade do cosseno. Os
filtros de tamanho mínimo do rosto também são os do serviço.

## Dados

- **30 imagens** em [`ai-service/avaliacao/dataset.json`](../ai-service/avaliacao/dataset.json),
  cada uma com página de origem, autor e licença.
- Retratos de **6 astronautas da NASA** (Josh Cassada, Nick Hague, Nicole Mann, Anne McClain,
  Jessica Meir, Andrew Morgan), obras do governo dos EUA em **domínio público**, obtidas do
  Wikimedia Commons. Os nomes vêm do título do arquivo e da página de origem.
- **24 fotos na galeria** e **6 de consulta** (uma por pessoa, sempre outra foto, de outra data).
  Três fotos da galeria têm duas pessoas, o que testa a indexação de vários rostos; uma delas
  tem pessoas que nunca são consultadas, como distratores.
- Rostos detectados: 33 em 30 imagens, exatamente o esperado (27 retratos de uma pessoa e
  3 fotos com duas).
- As imagens **não ficam no repositório**: rostos são dado biométrico, mesmo de pessoas públicas.
  O script as baixa para uma pasta ignorada pelo git.

## Resultados (modelo `buffalo_l`, CPU)

- Imagens: 30 (24 na galeria, 6 de consulta); rostos detectados: 33
- Pares consulta × foto avaliados: 144 (25 com a pessoa certa)
- Primeiro resultado correto: 100%
- Similaridade média, mesma pessoa: 0.716 (mínima 0.547)
- Similaridade média, pessoas diferentes: 0.043 (máxima 0.225)
- Melhor F1 no limiar 0.50 (padrão do serviço: 0.45)

| Limiar | Precisão | Revocação | F1 | Falsos positivos | Taxa de falso positivo |
|---:|---:|---:|---:|---:|---:|
| 0.20 | 96.2% | 100.0% | 0.980 | 1 | 0.8% |
| 0.25 | 100.0% | 100.0% | 1.000 | 0 | 0.0% |
| 0.30 | 100.0% | 100.0% | 1.000 | 0 | 0.0% |
| 0.35 | 100.0% | 100.0% | 1.000 | 0 | 0.0% |
| 0.40 | 100.0% | 100.0% | 1.000 | 0 | 0.0% |
| 0.45 | 100.0% | 100.0% | 1.000 | 0 | 0.0% |
| 0.50 | 100.0% | 100.0% | 1.000 | 0 | 0.0% |
| 0.55 | 100.0% | 96.0% | 0.980 | 0 | 0.0% |
| 0.60 | 100.0% | 88.0% | 0.936 | 0 | 0.0% |
| 0.65 | 100.0% | 72.0% | 0.837 | 0 | 0.0% |
| 0.70 | 100.0% | 60.0% | 0.750 | 0 | 0.0% |

Com o limiar padrão (0.45), por variação da consulta:

| Variação da selfie | Recusadas | Primeiro correto | Revocação | Falsos positivos |
|---|---:|---:|---:|---:|
| original | 0 de 6 | 100% | 100% | 0 |
| espelhada (câmera frontal) | 0 de 6 | 100% | 100% | 0 |
| inclinada 20° | 0 de 6 | 100% | 100% | 0 |
| pouca luz (40% do brilho) | 0 de 6 | 100% | 100% | 0 |
| desfocada (gaussiana 9 px) | 0 de 6 | 100% | 32% | 0 |
| compressão forte (JPEG 15) | 0 de 6 | 100% | 100% | 0 |
| rosto pequeno (~100 px) | 0 de 6 | 100% | 100% | 0 |

## Leitura dos resultados

- **Os limiares de 0,25 a 0,50 dão o mesmo resultado perfeito** neste conjunto: a pior
  similaridade entre fotos da mesma pessoa (0,55) fica bem acima da maior entre pessoas
  diferentes (0,23). Por isso o conjunto **não escolhe sozinho** o limiar.
- O padrão do serviço é **0,45**, dentro dessa faixa e no meio da recomendação usual para
  embeddings ArcFace (0,35 a 0,50). Ele pode ser trocado por evento ou por busca
  (`limiar` na requisição, `IA_LIMIAR_PADRAO` no ambiente).
- Subir o limiar troca revocação por precisão: de 0,55 em diante o serviço começa a deixar de
  mostrar fotos certas, sem ganho, porque já não havia falso positivo. Para venda de fotos,
  mostrar uma foto alheia é pior que deixar de mostrar uma certa, então o limiar não deve
  ficar abaixo de 0,40.
- **Desfoque é o ponto fraco medido**: com desfoque forte a revocação cai para 32%. Espelhar,
  inclinar, escurecer, comprimir e reduzir o rosto a cerca de 100 px não atrapalharam.
  A interface deve orientar a pessoa a tirar a selfie em foco e com luz.

## O que estes números NÃO provam

- **Amostra pequena**: 6 pessoas e 6 consultas. 100% aqui não significa 100% em campo; com tão
  poucos casos, o intervalo de confiança é largo.
- **Fotos fáceis**: retratos oficiais, bem iluminados, de frente, em alta resolução. Eventos reais
  têm gente de lado, de boné, com óculos, em movimento, com o rosto pequeno no fundo.
- **Pouca diversidade**: o conjunto não mede diferenças de desempenho entre tons de pele, idades
  e gêneros. Modelos de reconhecimento facial costumam errar mais com alguns grupos, e este
  teste não consegue dizer quais.
- **Variações sintéticas**: o espelhamento, o desfoque e o resto são aproximações de uma selfie
  ruim, não selfies reais.
- **Sem detecção de vivacidade**: uma foto de outra pessoa mostrada à câmera seria aceita como selfie.
  Por isso a busca é restrita a um evento, protegida por código de acesso, e cada foto
  entregue passa pelo pagamento.

## Próximos passos para medir melhor

1. Montar, com consentimento, um conjunto de fotos de evento (rostos de lado, pequenos, ocluídos).
2. Medir por faixa de tamanho do rosto, para ajustar `rosto_minimo_indexacao_px`.
3. Se o produto crescer, medir desempenho por grupo demográfico antes de qualquer uso real.

## Licença do modelo

Os modelos prontos do InsightFace (`buffalo_l`) são liberados apenas para **pesquisa não
comercial**. Este projeto é uma demonstração de portfólio. Um uso comercial exigiria licença do
InsightFace ou outro modelo; o motor fica atrás da interface `Motor`, então a troca não afeta
o resto do serviço.
