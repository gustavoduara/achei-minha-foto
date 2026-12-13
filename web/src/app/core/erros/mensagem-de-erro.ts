import { HttpErrorResponse } from '@angular/common/http';

interface Problema {
  title?: string;
  errors?: Record<string, string[]>;
}

/** Transforma qualquer falha em uma frase que a pessoa entende. */
export function mensagemDeErro(erro: unknown): string {
  if (!(erro instanceof HttpErrorResponse)) {
    return 'Algo deu errado. Tente novamente.';
  }
  if (erro.status === 0) {
    return 'Sem conexão com o servidor. Verifique a internet e tente novamente.';
  }
  if (erro.status === 429) {
    return 'Muitas tentativas em pouco tempo. Aguarde um instante.';
  }
  if (erro.status >= 500 && erro.status !== 503) {
    return 'O servidor teve um problema. Tente novamente em instantes.';
  }

  const problema = erro.error as Problema | null;
  const campos = Object.values(problema?.errors ?? {}).flat();
  return campos.join(' ') || problema?.title || 'Não foi possível concluir o pedido.';
}
