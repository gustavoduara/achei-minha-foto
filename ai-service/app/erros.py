from fastapi import FastAPI, Request
from fastapi.responses import JSONResponse


class ErroDeNegocio(Exception):
    """Erro esperado, com mensagem que pode ser mostrada a quem chamou."""

    def __init__(self, status: int, codigo: str, mensagem: str):
        super().__init__(mensagem)
        self.status = status
        self.codigo = codigo
        self.mensagem = mensagem


def registrar_tratadores(app: FastAPI) -> None:
    @app.exception_handler(ErroDeNegocio)
    async def _tratar(_: Request, erro: ErroDeNegocio) -> JSONResponse:
        # mesmo formato de campos da API principal (RFC 9457)
        return JSONResponse(
            status_code=erro.status,
            content={"title": erro.mensagem, "status": erro.status, "codigo": erro.codigo},
            media_type="application/problem+json",
        )
