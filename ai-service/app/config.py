from functools import lru_cache

from pydantic import Field
from pydantic_settings import BaseSettings, SettingsConfigDict


class Configuracoes(BaseSettings):
    """Lidas das variáveis de ambiente com prefixo IA_. Nada sensível tem valor padrão."""

    model_config = SettingsConfigDict(env_prefix="IA_", extra="ignore")

    banco_url: str
    # compartilhada com a API: quem não a tiver não consegue indexar nem buscar
    chave_api: str = Field(min_length=32)

    modelo_dir: str = "modelos/buffalo_l"
    deteccao_tamanho: int = Field(default=640, ge=160, le=1280)
    deteccao_confianca: float = Field(default=0.5, ge=0.1, le=0.99)

    # cosseno entre embeddings: acima do limiar, considera-se a mesma pessoa
    limiar_padrao: float = Field(default=0.45, ge=0.0, le=1.0)
    limite_padrao: int = Field(default=200, ge=1)
    limite_maximo: int = Field(default=500, ge=1)

    tamanho_maximo_bytes: int = 15 * 1024 * 1024
    pixels_maximos: int = 50_000_000
    # rostos menores que isto geram embeddings ruins e muitos falsos positivos
    rosto_minimo_indexacao_px: int = Field(default=40, ge=10)
    rosto_minimo_selfie_px: int = Field(default=80, ge=10)

    # quantas imagens passam pelo modelo ao mesmo tempo
    concorrencia: int = Field(default=2, ge=1, le=16)


@lru_cache
def obter_configuracoes() -> Configuracoes:
    return Configuracoes()  # type: ignore[call-arg]
