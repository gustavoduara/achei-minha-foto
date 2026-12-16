import logging
from contextlib import asynccontextmanager
from uuid import UUID

from fastapi import APIRouter, Depends, FastAPI, File, Form, Request, UploadFile
from fastapi.responses import JSONResponse
from starlette.formparsers import MultiPartParser

from app import migracoes
from app.config import Configuracoes, obter_configuracoes
from app.erros import ErroDeNegocio, registrar_tratadores
from app.esquemas import BuscaResposta, ExclusaoResposta, IndexacaoResposta
from app.motor import Motor, MotorInsightFace
from app.observabilidade import MiddlewareDeCorrelacao, configurar_logs
from app.repositorio import RepositorioDeRostos
from app.seguranca import exigir_chave
from app.servico import ServicoDeRostos

log = logging.getLogger("ia")

# o Starlette grava em disco os arquivos acima de 1 MB, e a selfie não pode tocar o disco;
# a folga cobre o maior arquivo aceito
MultiPartParser.spool_max_size = 16 * 1024 * 1024


def _ler(arquivo: UploadFile, maximo: int) -> bytes:
    conteudo = arquivo.file.read(maximo + 1)
    if len(conteudo) > maximo:
        raise ErroDeNegocio(
            413, "arquivo_grande", f"O arquivo passa de {maximo // 1024 // 1024} MB."
        )
    if not conteudo:
        raise ErroDeNegocio(422, "arquivo_vazio", "O arquivo está vazio.")
    return conteudo


def _servico(requisicao: Request) -> ServicoDeRostos:
    return requisicao.app.state.servico


v1 = APIRouter(prefix="/v1", dependencies=[Depends(exigir_chave)])


@v1.post("/indexar", response_model=IndexacaoResposta)
def indexar(
    requisicao: Request,
    evento_id: UUID = Form(),
    foto_id: UUID = Form(),
    imagem: UploadFile = File(),
    servico: ServicoDeRostos = Depends(_servico),
) -> IndexacaoResposta:
    """Detecta todos os rostos da foto e guarda os embeddings. Repetir a chamada substitui."""
    conteudo = _ler(imagem, requisicao.app.state.config.tamanho_maximo_bytes)
    return servico.indexar(evento_id, foto_id, conteudo)


@v1.post("/buscar", response_model=BuscaResposta)
def buscar(
    requisicao: Request,
    evento_id: UUID = Form(),
    selfie: UploadFile = File(),
    limiar: float | None = Form(default=None, ge=0.0, le=1.0),
    limite: int | None = Form(default=None, ge=1),
    servico: ServicoDeRostos = Depends(_servico),
) -> BuscaResposta:
    """Fotos do evento com o rosto da selfie, da mais para a menos parecida."""
    conteudo = _ler(selfie, requisicao.app.state.config.tamanho_maximo_bytes)
    return servico.buscar(evento_id, conteudo, limiar, limite)


@v1.delete("/eventos/{evento_id}/fotos/{foto_id}/rostos", response_model=ExclusaoResposta)
def excluir_foto(
    evento_id: UUID, foto_id: UUID, servico: ServicoDeRostos = Depends(_servico)
) -> ExclusaoResposta:
    return ExclusaoResposta(rostos_removidos=servico.excluir_foto(evento_id, foto_id))


@v1.post("/eventos/{evento_id}/rostos/excluir-semelhantes", response_model=ExclusaoResposta)
def excluir_do_titular(
    requisicao: Request,
    evento_id: UUID,
    selfie: UploadFile = File(),
    limiar: float | None = Form(default=None, ge=0.0, le=1.0),
    servico: ServicoDeRostos = Depends(_servico),
) -> ExclusaoResposta:
    """Apaga os rostos do evento parecidos com a selfie, a pedido do titular dos dados."""
    conteudo = _ler(selfie, requisicao.app.state.config.tamanho_maximo_bytes)
    return ExclusaoResposta(
        rostos_removidos=servico.excluir_do_titular(evento_id, conteudo, limiar)
    )


@v1.delete("/eventos/{evento_id}/rostos", response_model=ExclusaoResposta)
def excluir_evento(
    evento_id: UUID, servico: ServicoDeRostos = Depends(_servico)
) -> ExclusaoResposta:
    """Apaga todos os embeddings do evento (usado ao fim da retenção)."""
    return ExclusaoResposta(rostos_removidos=servico.excluir_evento(evento_id))


saude = APIRouter(prefix="/saude")


@saude.get("/viva")
def viva() -> dict[str, str]:
    return {"status": "viva"}


@saude.get("/pronta")
def pronta(requisicao: Request) -> JSONResponse:
    # o servico só existe depois que o modelo carregou
    servico = getattr(requisicao.app.state, "servico", None)
    banco = requisicao.app.state.repositorio.pronto() if servico else False
    ok = servico is not None and banco
    return JSONResponse(
        status_code=200 if ok else 503,
        content={
            "status": "pronta" if ok else "indisponivel",
            "modelo": servico is not None,
            "banco": banco,
        },
    )


def criar_app(
    config: Configuracoes | None = None,
    motor: Motor | None = None,
    repositorio: RepositorioDeRostos | None = None,
) -> FastAPI:
    """Monta a aplicação. Motor e repositório podem ser trocados, o que facilita os testes."""

    @asynccontextmanager
    async def ciclo_de_vida(app: FastAPI):
        cfg = config or obter_configuracoes()
        app.state.config = cfg
        repo = repositorio
        if repo is None:
            migracoes.aplicar(cfg.banco_url)
            repo = RepositorioDeRostos(cfg.banco_url)
        app.state.repositorio = repo
        eng = motor or MotorInsightFace(
            cfg.modelo_dir, cfg.deteccao_tamanho, cfg.deteccao_confianca
        )
        app.state.servico = ServicoDeRostos(cfg, eng, repo)
        log.info("serviço de ia pronto")
        yield
        repo.fechar()

    app = FastAPI(title="Achei Minha Foto: serviço de IA", version="0.4.0", lifespan=ciclo_de_vida)
    registrar_tratadores(app)
    app.add_middleware(MiddlewareDeCorrelacao)
    app.include_router(v1)
    app.include_router(saude)
    return app


def app_padrao() -> FastAPI:
    """Ponto de entrada do uvicorn: uvicorn app.main:app_padrao --factory."""
    configurar_logs()
    return criar_app()
