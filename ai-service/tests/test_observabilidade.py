import json
import logging
import re

from fastapi.testclient import TestClient

from app.observabilidade import FormatadorJson, MiddlewareDeCorrelacao, correlacao, escolher_id


def test_aproveita_id_bem_formado_e_troca_o_resto():
    assert escolher_id("envio-rastreado-42") == "envio-rastreado-42"
    for ruim in (None, "", "curto", "com espaco no meio", "a" * 65, "linha\nfalsa-123"):
        assert re.fullmatch("[0-9a-f]{32}", escolher_id(ruim))


def test_formata_uma_linha_json_com_o_id():
    registro = logging.LogRecord("ia", logging.INFO, "x", 1, "olá %s", ("mundo",), None)
    marca = correlacao.set("abc12345")
    try:
        linha = json.loads(FormatadorJson().format(registro))
    finally:
        correlacao.reset(marca)

    assert linha["mensagem"] == "olá mundo"
    assert linha["CorrelationId"] == "abc12345"
    assert linha["nivel"] == "INFO"


def test_middleware_devolve_o_id_e_o_mantem_durante_a_requisicao(caplog):
    from fastapi import FastAPI

    app = FastAPI()
    app.add_middleware(MiddlewareDeCorrelacao)

    @app.get("/eco")
    def eco() -> dict[str, str | None]:
        # rota síncrona roda em outra thread: o id precisa acompanhar
        return {"id": correlacao.get()}

    with caplog.at_level(logging.INFO, logger="ia.http"):
        resposta = TestClient(app).get("/eco", headers={"X-Correlation-Id": "teste-12345"})

    assert resposta.json() == {"id": "teste-12345"}
    assert resposta.headers["x-correlation-id"] == "teste-12345"
    campos = [r.campos for r in caplog.records if r.name == "ia.http"]
    assert campos and campos[0]["caminho"] == "/eco" and campos[0]["status"] == 200
    assert correlacao.get() is None
