from dataclasses import dataclass
from typing import Protocol

import numpy as np

TAMANHO_DO_EMBEDDING = 512


@dataclass(frozen=True)
class Rosto:
    """Um rosto detectado: embedding normalizado (norma 1), caixa e confiança da detecção."""

    embedding: np.ndarray
    caixa: tuple[int, int, int, int]  # x1, y1, x2, y2
    confianca: float

    @property
    def lado_menor(self) -> int:
        x1, y1, x2, y2 = self.caixa
        return min(x2 - x1, y2 - y1)

    @property
    def area(self) -> int:
        x1, y1, x2, y2 = self.caixa
        return max(0, x2 - x1) * max(0, y2 - y1)


class Motor(Protocol):
    """Detecta rostos e calcula seus embeddings. A imagem é BGR, como no OpenCV."""

    def detectar(self, imagem: np.ndarray) -> list[Rosto]: ...


def normalizar(vetor: np.ndarray) -> np.ndarray:
    vetor = np.asarray(vetor, dtype=np.float32)
    norma = float(np.linalg.norm(vetor))
    if norma == 0.0:
        raise ValueError("embedding nulo")
    return vetor / norma


class MotorInsightFace:
    """SCRFD para detectar e ArcFace (iResNet50) para os embeddings, pelo InsightFace."""

    def __init__(self, pasta_do_modelo: str, tamanho_da_deteccao: int, confianca: float):
        # a importação fica aqui para que os testes sem modelo não precisem carregá-la
        from insightface.app import FaceAnalysis

        self._analise = FaceAnalysis(
            name=pasta_do_modelo,
            allowed_modules=["detection", "recognition"],
            providers=["CPUExecutionProvider"],
        )
        self._analise.prepare(
            ctx_id=-1,
            det_thresh=confianca,
            det_size=(tamanho_da_deteccao, tamanho_da_deteccao),
        )

    def detectar(self, imagem: np.ndarray) -> list[Rosto]:
        rostos = []
        for rosto in self._analise.get(imagem):
            x1, y1, x2, y2 = (int(v) for v in rosto.bbox)
            rostos.append(
                Rosto(
                    embedding=normalizar(rosto.embedding),
                    caixa=(x1, y1, x2, y2),
                    confianca=float(rosto.det_score),
                )
            )
        return rostos
