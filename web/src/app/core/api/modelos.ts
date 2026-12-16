/** Contratos da API (ver api/README.md). Os enums chegam como texto. */
export type Perfil = 'Admin' | 'Fotografo' | 'Convidado';

export interface Usuario {
  id: string;
  nome: string;
  email: string;
  perfil: Perfil;
}

export interface Tokens {
  accessToken: string;
  expiraEm: string;
  refreshToken: string;
  usuario: Usuario;
}

export type StatusEvento = 'Rascunho' | 'Publicado' | 'Encerrado';

export interface Evento {
  id: string;
  nome: string;
  /** Somente a data: aaaa-mm-dd. */
  data: string;
  precoPorFoto: number;
  local: string | null;
  descricao: string | null;
  diasRetencao: number;
  codigoAcesso: string;
  status: StatusEvento;
  criadoEm: string;
}

export interface EventoRequest {
  nome: string;
  data: string;
  precoPorFoto: number;
  local: string | null;
  descricao: string | null;
  diasRetencao: number;
}

export interface Pagina<T> {
  itens: T[];
  numero: number;
  tamanho: number;
  total: number;
}

export type StatusFoto = 'Pendente' | 'Processando' | 'Indexada' | 'Falhou';

export interface Foto {
  id: string;
  nomeOriginal: string;
  status: StatusFoto;
  quantidadeRostos: number;
  tamanhoBytes: number;
  criadoEm: string;
  urlMiniatura: string;
  urlVisualizacao: string;
  motivoDaFalha: string | null;
}

export interface EnvioResposta {
  aceitas: Foto[];
  recusadas: { nome: string; motivo: string }[];
}

export interface ResumoDoEvento {
  eventoId: string;
  total: number;
  pendentes: number;
  processando: number;
  indexadas: number;
  falharam: number;
}

export interface ProgressoDoEvento {
  foto: {
    eventoId: string;
    fotoId: string;
    status: StatusFoto;
    quantidadeRostos: number;
    motivo: string | null;
  };
  resumo: ResumoDoEvento;
}

/** O que o convidado vê do evento antes de aceitar o termo. */
export interface EventoPublico {
  nome: string;
  data: string;
  local: string | null;
  versaoTermo: string;
  finalidade: string;
  excluirRostosEm: string;
  precoPorFoto: number;
}

export interface Consentimento {
  comprovante: string;
  versaoTermo: string;
  finalidade: string;
  registradoEm: string;
}

export interface FotoEncontrada {
  id: string;
  urlMiniatura: string;
  urlVisualizacao: string;
}

export interface Busca {
  total: number;
  fotos: FotoEncontrada[];
}

export interface Exclusao {
  rostosRemovidos: number;
}

export type StatusDoPedido = 'AguardandoPagamento' | 'Pago' | 'Cancelado';

export interface ItemDoPedido {
  fotoId: string;
  preco: number;
  urlMiniatura: string;
  /** Só depois de pago, e vale por pouco tempo. */
  urlDownload: string | null;
}

export interface Pedido {
  id: string;
  status: StatusDoPedido;
  eventoNome: string;
  total: number;
  expiraEm: string;
  pixCopiaECola: string | null;
  /** O provedor é o simulado: a tela pode oferecer o botão de pagar de mentira. */
  simulado: boolean;
  pagoEm: string | null;
  validadeDosLinks: string | null;
  itens: ItemDoPedido[];
}

export interface PedidoCriado {
  /** Aparece só nesta resposta: é o que abre o pedido. */
  token: string;
  pedido: Pedido;
}

export interface Venda {
  pedidoId: string;
  eventoNome: string;
  pagoEm: string;
  fotos: number;
  total: number;
  comprador: string;
}

export interface Vendas {
  totais: { pedidos: number; fotos: number; receita: number };
  porEvento: {
    eventoId: string;
    eventoNome: string;
    pedidos: number;
    fotos: number;
    receita: number;
  }[];
  pedidos: Pagina<Venda>;
}
