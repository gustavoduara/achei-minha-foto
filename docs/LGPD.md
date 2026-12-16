# LGPD: tratamento de dados pessoais

> Rascunho técnico escrito pelo time de desenvolvimento para descrever **o que o sistema faz** com
> os dados. Não é parecer jurídico: o texto da política de privacidade e a definição das bases legais
> devem ser revisados por um profissional antes de qualquer uso comercial. Este é um projeto de
> portfólio, sem operação real.

## 1. Quais dados são tratados

| Dado | De quem | Para quê | Onde fica | Por quanto tempo |
|---|---|---|---|---|
| Selfie | Convidado | Comparar com os rostos das fotos | **Só em memória**, durante a busca | Descartada ao fim da requisição |
| Embedding dos rostos das fotos (dado biométrico) | Pessoas fotografadas | Permitir a busca por selfie | Schema `ia` do PostgreSQL | Até o fim da retenção do evento (padrão 30 dias após a data, máximo 180) |
| Fotos do evento | Pessoas fotografadas | Venda e entrega | MinIO | Definido pelo fotógrafo |
| Consentimento (versão do termo, finalidade, data, hash do segredo) | Convidado | Provar o aceite | PostgreSQL | Enquanto houver o evento, como prova |
| Auditoria (tipo, evento, data, quantidade) | Sistema | Provar exclusões e revogações | PostgreSQL | Não é apagada pela aplicação |
| Conta (nome, e-mail, hash da senha) | Fotógrafo | Acesso ao painel | PostgreSQL | Enquanto a conta existir |

O convidado **não tem conta nem informa nome ou e-mail** para buscar suas fotos. O embedding é dado
biométrico, portanto dado pessoal sensível (LGPD, art. 5º, II).

## 2. Como cada princípio foi aplicado

- **Finalidade e adequação:** o texto que o convidado aceita (`TermoDePrivacidade`) diz que a selfie
  serve só para encontrar as fotos do evento.
- **Necessidade:** a selfie não é gravada; só se guarda o embedding das fotos, e só dos rostos com
  tamanho útil.
- **Livre acesso e consentimento:** nenhuma busca ocorre sem o comprovante do consentimento, e ele é
  específico de um evento. A API devolve `403` sem comprovante, com comprovante de outro evento ou
  revogado.
- **Segurança:** HTTPS (HSTS), cabeçalhos de segurança, limite de requisições, segredos fora do
  repositório, URLs temporárias para arquivos, versões públicas sempre com marca d'água e sem metadados.
- **Prevenção e responsabilização:** a auditoria registra cada consentimento, revogação, exclusão
  pedida pelo titular e exclusão automática, sem guardar dado pessoal.

## 3. Direitos do titular

| Direito | Como exercer |
|---|---|
| Revogar o consentimento | `DELETE /api/publico/consentimentos` com o cabeçalho `X-Consentimento` |
| Eliminação dos dados biométricos | `POST /api/publico/eventos/{codigo}/exclusao` com selfie e o comprovante: apaga os rostos parecidos com a selfie, preservando os de terceiros, e revoga o consentimento |
| Informação sobre o tratamento | Este documento e o termo exibido antes da selfie |

Quem perde o comprovante não consegue revogar por conta própria; nesse caso o pedido deve ser feito
ao fotógrafo responsável pelo evento, que pode reduzir o prazo de retenção (mínimo de 1 dia) ou encerrar o evento, o que apaga todos os rostos na
execução seguinte da retenção.

A comparação de rostos é probabilística. O pedido de exclusão usa o mesmo limiar da busca (padrão
0,45; ver [PRECISAO.md](PRECISAO.md)), então pode, raramente, apagar o rosto de uma pessoa parecida
ou deixar passar uma foto em que o titular está de perfil ou com o rosto parcialmente coberto.

## 4. Retenção e exclusão automática

Um job na API roda ao subir e a cada hora (`Lgpd:IntervaloDaRetencaoEmMinutos`). Para cada evento
encerrado, ou cuja data mais os dias de retenção já passou, ele:

1. pede à IA que apague todos os rostos do evento;
2. marca o evento (`BiometriaExcluidaEm`), o que fecha a busca e impede novas fotos;
3. grava um registro de auditoria com a quantidade apagada.

Se a IA estiver fora do ar nada é marcado e a próxima execução tenta de novo: a exclusão nunca é
dada como feita sem ter sido. As fotos com marca d'água continuam à venda.

Depois de publicado, o prazo só pode ser antecipado, nunca adiado: vale a data que o convidado aceitou.

## 5. Papéis (a definir com o responsável jurídico)

- **Controlador:** em geral o fotógrafo ou o organizador do evento, que decide a finalidade.
- **Operador:** quem opera a plataforma em nome dele.
- **Encarregado (DPO):** a nomear.

## 6. Riscos conhecidos

- O modelo de reconhecimento (InsightFace `buffalo_l`) é licenciado para pesquisa não comercial
  ([ADR 8](adr/0008-modelos-insightface.md)); uso comercial exige outro modelo ou licença.
- Reconhecimento facial tem taxas de erro desiguais entre grupos demográficos; a medição feita está em
  [PRECISAO.md](PRECISAO.md).
- Menores de idade: a base legal e o consentimento do responsável precisam ser tratados antes de
  eventos escolares ou infantis.
- O comprovante é um segredo do convidado, guardado no aparelho dele.

## 7. Texto do termo (versão 1.0)

> Para encontrar suas fotos, vamos comparar o seu rosto, na selfie, com os rostos das fotos deste
> evento. A selfie não é guardada. Os rostos das fotos ficam armazenados até o fim do prazo de retenção
> do evento e depois são apagados. Você pode revogar o consentimento e pedir a exclusão dos seus
> dados a qualquer momento.

Mudou o texto, muda a versão: cada consentimento guarda a versão que a pessoa viu.
