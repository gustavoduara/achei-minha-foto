FROM node:24-alpine@sha256:0b019592717d952c939500c73f855a8441f7b6d0b9ad4b4cdcaf086c7de477c4 AS build
WORKDIR /w
# as dependências ficam em cache enquanto o lock não muda
COPY package.json package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY . .
RUN npm run build

FROM nginx:alpine@sha256:15306c4d74667b1bc983f3683fd35331b2eceb1325c860df6905b568b3a0ebbb
# o entrypoint da imagem troca as variáveis de ambiente nos modelos
COPY nginx/default.conf.template /etc/nginx/templates/default.conf.template
COPY nginx/cabecalhos.conf.template /etc/nginx/templates/cabecalhos.inc.template
COPY --from=build /w/dist/achei-minha-foto-web/browser /usr/share/nginx/html
# sem root: o pid vai para /tmp, as pastas que o nginx grava passam a ser dele e a porta é alta
RUN sed -i 's#^pid .*#pid /tmp/nginx.pid;#; /^user /d' /etc/nginx/nginx.conf \
 && chown -R nginx:nginx /etc/nginx/conf.d /var/cache/nginx
USER nginx
EXPOSE 8080
