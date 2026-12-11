import pytest
from pydantic import ValidationError

from app.config import Configuracoes


def test_chave_curta_e_recusada(monkeypatch):
    monkeypatch.setenv("IA_BANCO_URL", "postgresql://x")
    monkeypatch.setenv("IA_CHAVE_API", "curta")

    with pytest.raises(ValidationError):
        Configuracoes()


def test_valores_padrao_e_leitura_do_ambiente(monkeypatch):
    monkeypatch.setenv("IA_BANCO_URL", "postgresql://x")
    monkeypatch.setenv("IA_CHAVE_API", "k" * 32)
    monkeypatch.setenv("IA_LIMIAR_PADRAO", "0.6")

    config = Configuracoes()

    assert config.limiar_padrao == 0.6
    assert config.concorrencia == 2


def test_sem_banco_nao_sobe(monkeypatch):
    monkeypatch.delenv("IA_BANCO_URL", raising=False)
    monkeypatch.setenv("IA_CHAVE_API", "k" * 32)

    with pytest.raises(ValidationError):
        Configuracoes(_env_file=None)
