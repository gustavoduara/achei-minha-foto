import hmac

from fastapi import Header, Request

from app.erros import ErroDeNegocio


def exigir_chave(requisicao: Request, x_api_key: str | None = Header(default=None)) -> None:
    """Só deixa passar quem envia a chave compartilhada com a API."""
    esperada = requisicao.app.state.config.chave_api
    # comparação em tempo constante, para a demora não revelar a chave
    if x_api_key is None or not hmac.compare_digest(
        x_api_key.encode("utf-8"), esperada.encode("utf-8")
    ):
        raise ErroDeNegocio(401, "nao_autorizado", "Chave de api ausente ou inválida.")
