FROM python:3.12-slim@sha256:5b5fe805d367f8f5a359ded6ab2652b7f9a206453ee6ee789c0045ba6ec15016 AS dependencias
ENV PIP_NO_CACHE_DIR=1 PIP_DISABLE_PIP_VERSION_CHECK=1
WORKDIR /w
COPY requirements.txt ./
# o insightface exige o opencv-python completo, que precisa de bibliotecas gráficas;
# no servidor basta a versão headless, que traz o mesmo módulo cv2
RUN python -m venv /venv \
 && /venv/bin/pip install -r requirements.txt \
 && /venv/bin/pip uninstall -y opencv-python opencv-python-headless \
 && /venv/bin/pip install --no-deps opencv-python-headless==5.1.0.95

# o modelo vem do release oficial e é conferido por sha256 (ver scripts/baixar_modelo.py)
FROM python:3.12-slim@sha256:5b5fe805d367f8f5a359ded6ab2652b7f9a206453ee6ee789c0045ba6ec15016 AS modelo
WORKDIR /w
COPY scripts/baixar_modelo.py scripts/
RUN python scripts/baixar_modelo.py /modelos

FROM python:3.12-slim@sha256:5b5fe805d367f8f5a359ded6ab2652b7f9a206453ee6ee789c0045ba6ec15016
# libgomp: paralelismo do onnxruntime
RUN apt-get update \
 && apt-get install -y --no-install-recommends libgomp1 \
 && rm -rf /var/lib/apt/lists/* \
 && useradd --system --uid 10001 --no-create-home ia
WORKDIR /app
ENV PATH=/venv/bin:$PATH PYTHONUNBUFFERED=1 PYTHONDONTWRITEBYTECODE=1 \
    IA_MODELO_DIR=/modelos/buffalo_l
COPY --from=dependencias /venv /venv
COPY --from=modelo /modelos /modelos
COPY app app
COPY migracoes migracoes
USER ia
EXPOSE 8000
HEALTHCHECK --interval=10s --timeout=5s --start-period=30s --retries=10 \
  CMD python -c "import urllib.request as u; u.urlopen('http://127.0.0.1:8000/saude/pronta', timeout=4)"
CMD ["uvicorn", "app.main:app_padrao", "--factory", "--host", "0.0.0.0", "--port", "8000"]
