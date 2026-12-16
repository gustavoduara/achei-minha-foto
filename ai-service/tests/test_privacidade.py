from starlette.formparsers import MultiPartParser

from app import main  # noqa: F401  (importar aplica a configuração)
from app.config import Configuracoes


def test_arquivo_do_maior_tamanho_aceito_fica_em_memoria():
    maximo = Configuracoes.model_fields["tamanho_maximo_bytes"].default

    assert MultiPartParser.spool_max_size > maximo
