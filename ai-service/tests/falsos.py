"""Motor e repositório em memória, para testar a API sem modelo nem banco."""

from uuid import UUID

import numpy as np

from app.motor import Rosto, normalizar
from app.repositorio import Correspondencia


def rosto(vetor: list[float], lado: int = 120, confianca: float = 0.99) -> Rosto:
    base = np.zeros(512, dtype=np.float32)
    base[: len(vetor)] = vetor
    return Rosto(embedding=normalizar(base), caixa=(0, 0, lado, lado), confianca=confianca)


class MotorFalso:
    """Devolve os rostos que o teste configurou, sem olhar a imagem."""

    def __init__(self, rostos: list[Rosto] | None = None):
        self.rostos = rostos or []
        self.chamadas = 0

    def detectar(self, imagem: np.ndarray) -> list[Rosto]:
        self.chamadas += 1
        return list(self.rostos)


class RepositorioFalso:
    def __init__(self):
        self.dados: dict[tuple[UUID, UUID], list[Rosto]] = {}
        self.fechado = False

    def pronto(self) -> bool:
        return True

    def fechar(self) -> None:
        self.fechado = True

    def substituir(self, evento_id, foto_id, rostos) -> None:
        self.dados[(evento_id, foto_id)] = list(rostos)

    def buscar(self, evento_id, embedding, limiar, limite) -> list[Correspondencia]:
        achadas = []
        for (evento, foto), rostos in self.dados.items():
            if evento != evento_id or not rostos:
                continue
            melhor = max(float(r.embedding @ embedding) for r in rostos)
            if melhor >= limiar:
                achadas.append(Correspondencia(foto, melhor))
        achadas.sort(key=lambda c: -c.similaridade)
        return achadas[:limite]

    def excluir_semelhantes(self, evento_id, embedding, limiar) -> int:
        removidos = 0
        for (evento, foto), rostos in list(self.dados.items()):
            if evento != evento_id:
                continue
            ficam = [r for r in rostos if float(r.embedding @ embedding) < limiar]
            removidos += len(rostos) - len(ficam)
            self.dados[(evento, foto)] = ficam
        return removidos

    def excluir_foto(self, evento_id, foto_id) -> int:
        return len(self.dados.pop((evento_id, foto_id), []))

    def excluir_evento(self, evento_id) -> int:
        chaves = [k for k in self.dados if k[0] == evento_id]
        return sum(len(self.dados.pop(k)) for k in chaves)
