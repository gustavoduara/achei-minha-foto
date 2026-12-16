# Auditoria e checklist de entrega

Feita no fim do projeto por duas revisões que não participaram do código: uma de segurança e LGPD, outra de
bugs e qualidade. Os achados vieram da leitura do código; os corrigidos ganharam teste quando dava para
reproduzir.

## Corrigidos

| Achado | Gravidade |
|---|---|
| Rostos regravados depois da retenção ou da exclusão, por indexação simultânea | alta |
| Exclusão de foto ou evento deixava rostos e arquivos órfãos se a IA ou o armazenamento falhassem | alta |
| Limite de requisições dividido entre todos os visitantes, por causa do nginx | alta |
| Selfie gravada em arquivo temporário na API e na IA | alta |
| Evento encerrado guardava os rostos até o fim do prazo, sem o convidado poder pedir a exclusão | alta |
| Pedido abandonado ou cancelado impedia excluir a foto para sempre | alta |
| Formulários aceitavam valores que a API recusa, com retenção padrão de 90 dias em vez de 30 | alta |
| Prazo de retenção podia ser adiado depois do consentimento | média |
| Cancelamento por expiração podia sobrescrever um pagamento simultâneo | média |
| Pagamento dependia do webhook ou da página aberta | média |
| Timeout do provedor deixava o pedido preso | média |
| A fila indexava uma foto por vez e reprocessava cópias de fotos que falharam | média |
| Erros invisíveis no termo e no pedido; progresso ao vivo não reconectava | média |
| Seleção acima do limite de fotos por pedido | média |
| Nome de download com aspas, imagem gigante na IA e corpo grande demais davam erro | baixa |
| Saída durante a renovação da sessão reabria a sessão | baixa |

## Aceitos, com o motivo

| Achado | Por que fica |
|---|---|
| Selfie de outra pessoa é aceita | Exige prova de vida, fora do escopo; documentado em [LGPD.md](LGPD.md) |
| Sem declaração do fotógrafo sobre quem aparece nas fotos | Depende de definição jurídica |
| Estorno não revoga o download | Precisa do provedor real para ser testado |
| Sem exclusão de conta e sem prazo para o e-mail do comprador | Depende da política de retenção de registros de venda |
| Exclusão do titular não impede reindexação posterior | Bloquear exigiria guardar um vetor da pessoa, o que também é dado biométrico |
| IA usa o mesmo usuário de banco da API | Aceitável no ambiente local; listado em [PRODUCAO.md](PRODUCAO.md) |
| Envio repetido duplica a foto | O fotógrafo vê e exclui |
| Cadastro revela se o e-mail existe | Comportamento comum; há limite de requisições |
| URLs temporárias da listagem vencem com a tela aberta | Recarregar a página resolve |

## Checklist de portfólio

- [x] Sobe do zero com um comando
- [x] CI com formatação, lint, testes, cobertura e ponta a ponta em todo PR
- [x] Contêineres da aplicação sem root
- [x] README com capturas, estudo de caso e decisões registradas
- [x] Sem segredos, fotos de pessoas reais fora do domínio público ou modelos no repositório
- [x] Licenças e limitações declaradas
- [ ] Pagamento testado no sandbox do Mercado Pago (precisa de credenciais)
- [ ] Implantado em um servidor público
