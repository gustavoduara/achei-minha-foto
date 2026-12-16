"""Identificador de correlação e logs em JSON, uma linha por evento (ADR 21)."""

import json
import logging
import re
import sys
import time
import uuid
from contextvars import ContextVar
from datetime import UTC, datetime

CABECALHO = "x-correlation-id"
_ACEITAVEL = re.compile(r"[A-Za-z0-9._-]{8,64}")
correlacao: ContextVar[str | None] = ContextVar("correlacao", default=None)

log = logging.getLogger("ia.http")


def escolher_id(recebido: str | None) -> str:
    """Aproveita o id recebido só se for seguro escrevê-lo em log; senão cria outro."""
    if recebido and _ACEITAVEL.fullmatch(recebido):
        return recebido
    return uuid.uuid4().hex


class FormatadorJson(logging.Formatter):
    def format(self, registro: logging.LogRecord) -> str:
        linha = {
            "instante": datetime.fromtimestamp(registro.created, UTC).isoformat(),
            "nivel": registro.levelname,
            "origem": registro.name,
            "mensagem": registro.getMessage(),
        }
        if (atual := correlacao.get()) is not None:
            linha["CorrelationId"] = atual
        linha.update(getattr(registro, "campos", {}))
        if registro.exc_info:
            linha["erro"] = self.formatException(registro.exc_info)
        return json.dumps(linha, ensure_ascii=False)


def configurar_logs() -> None:
    saida = logging.StreamHandler(sys.stdout)
    saida.setFormatter(FormatadorJson())
    raiz = logging.getLogger()
    raiz.handlers = [saida]
    raiz.setLevel(logging.INFO)
    for nome in ("uvicorn", "uvicorn.error"):
        logger = logging.getLogger(nome)
        logger.handlers = []
        logger.propagate = True
    # a linha de cada requisição sai do middleware, com o id de correlação
    logging.getLogger("uvicorn.access").disabled = True


class MiddlewareDeCorrelacao:
    """Define o id de cada requisição, devolve-o na resposta e registra como ela terminou."""

    def __init__(self, app) -> None:
        self.app = app

    async def __call__(self, escopo, receber, enviar) -> None:
        if escopo["type"] != "http":
            await self.app(escopo, receber, enviar)
            return

        cabecalhos = dict(escopo["headers"])
        recebido = cabecalhos.get(CABECALHO.encode(), b"").decode("latin-1")
        atual = escolher_id(recebido)
        marca = correlacao.set(atual)
        inicio = time.perf_counter()
        status = 500

        async def responder(mensagem) -> None:
            nonlocal status
            if mensagem["type"] == "http.response.start":
                status = mensagem["status"]
                mensagem["headers"] = [*mensagem["headers"], (CABECALHO.encode(), atual.encode())]
            await enviar(mensagem)

        try:
            await self.app(escopo, receber, responder)
        finally:
            # as verificações de saúde acontecem o tempo todo e não dizem nada
            if not escopo["path"].startswith("/saude"):
                campos = {
                    "metodo": escopo["method"],
                    "caminho": escopo["path"],
                    "status": status,
                    "duracao_ms": round((time.perf_counter() - inicio) * 1000, 1),
                }
                log.info("requisição atendida", extra={"campos": campos})
            correlacao.reset(marca)
