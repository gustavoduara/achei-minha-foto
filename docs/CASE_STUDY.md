# Estudo de caso

## O problema

Depois de uma corrida ou formatura, o convidado precisa garimpar centenas de fotos para achar as suas, e o
fotógrafo vende pouco por isso. A ideia: enviar uma selfie, ver só as próprias fotos e pagar na hora.

As restrições vieram junto. Rosto é dado biométrico, sensível pela LGPD; reconhecer rostos é lento para
caber no envio das fotos; e o original não pode vazar antes do pagamento.

## Como foi construído

Onze fases, uma branch e uma entrega por vez, com tag ao fim de cada uma. O [plano](PLANO.md) veio antes do
código, e cada escolha com alternativa razoável virou um [ADR](adr/README.md).

## Decisões que definiram o projeto

| Decisão | Por quê | O que se abre mão |
|---|---|---|
| [Busca exata no pgvector](adr/0007-pgvector-busca-exata.md) | Cada busca olha só um evento: poucos milhares de vetores | Um índice aproximado, se os eventos crescerem muito |
| [Fila com o banco como fonte da verdade](adr/0016-fila-de-indexacao.md) | A fila pode cair sem perder foto | Uma varredura periódica a mais |
| [IA sem acesso ao armazenamento](adr/0015-ia-recebe-os-bytes-da-imagem.md) | Menos credenciais num serviço que processa arquivos de terceiros | A imagem trafega duas vezes |
| [Sem conta para o convidado](adr/0019-front-publico.md) | Menos atrito e menos dado pessoal | Quem perde o comprovante depende do fotógrafo |
| [Confirmar pagamento consultando o provedor](adr/0020-pedido-pagamento-e-entrega.md) | Um webhook forjado ou repetido não libera nada | Uma chamada a mais por aviso |

## O que deu errado e o que ensinou

- **O cliente do RabbitMQ não refez o consumidor** depois de reiniciar o broker, apesar da recuperação
  automática. Só apareceu derrubando o serviço de verdade; o consumidor passou a reconectar do zero.
- **A política de conteúdo do nginx bloqueava imagens** que os testes de unidade davam como certas. Verificar
  no navegador real virou parte de cada fase.
- **O webhook conferia a assinatura sobre um corpo vazio** quando o tipo era de formulário, porque o framework
  lia o corpo antes. Achado com `curl` contra o ambiente inteiro.
- **A auditoria final achou o que os testes não procuravam**: rostos regravados por uma indexação que corria
  junto com a exclusão, um limite de requisições dividido por todos os visitantes e selfies que iam para
  arquivo temporário. Ver [a auditoria](AUDITORIA.md).

A lição comum: teste com dublê confirma o que se imaginou; concorrência, proxy e configuração padrão de
framework pedem teste contra o sistema real e uma revisão de quem não escreveu o código.

## Resultados medidos

- Precisão do reconhecimento: ver [PRECISAO.md](PRECISAO.md), com os dados e o que eles não provam.
- Cobertura de linhas: API 96%, serviço de IA 98%, front-end 92%.
- Três fluxos de ponta a ponta no navegador rodam a cada PR, num ambiente subido do zero.

## O que faria diferente num produto real

Trocar o modelo por um com licença comercial, exigir prova de vida na selfie, testar o pagamento com o
provedor de verdade, separar o worker da API e ter revisão jurídica do tratamento de dados.
