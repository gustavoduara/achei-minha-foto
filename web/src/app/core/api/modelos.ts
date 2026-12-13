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
