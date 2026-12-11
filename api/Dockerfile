FROM mcr.microsoft.com/dotnet/sdk:10.0@sha256:aff8e56307cc2389d1b07d60a2d9512402361d445be6e24630e1edf89ae50bcd AS build
WORKDIR /src

# os projetos são copiados antes do código para a restauração ficar em cache
COPY Directory.Build.props Directory.Packages.props ./
COPY src/AcheiMinhaFoto.Domain/*.csproj src/AcheiMinhaFoto.Domain/
COPY src/AcheiMinhaFoto.Application/*.csproj src/AcheiMinhaFoto.Application/
COPY src/AcheiMinhaFoto.Infrastructure/*.csproj src/AcheiMinhaFoto.Infrastructure/
COPY src/AcheiMinhaFoto.Api/*.csproj src/AcheiMinhaFoto.Api/
RUN dotnet restore src/AcheiMinhaFoto.Api

COPY src/ src/
RUN dotnet publish src/AcheiMinhaFoto.Api -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine@sha256:9dd98219c969bce690111b002347724bbcb903c4604ec3bd09b452ed640b816a
# a imagem alpine vem sem dados de cultura (a validação usa pt-BR)
# e sem fontes (a marca d'água é um texto)
RUN apk add --no-cache icu-libs icu-data-full fontconfig ttf-dejavu
ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "AcheiMinhaFoto.Api.dll"]
