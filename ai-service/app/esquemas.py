from uuid import UUID

from pydantic import BaseModel


class IndexacaoResposta(BaseModel):
    evento_id: UUID
    foto_id: UUID
    rostos_detectados: int
    rostos_indexados: int


class FotoEncontrada(BaseModel):
    foto_id: UUID
    similaridade: float


class BuscaResposta(BaseModel):
    evento_id: UUID
    limiar: float
    total: int
    fotos: list[FotoEncontrada]


class ExclusaoResposta(BaseModel):
    rostos_removidos: int
