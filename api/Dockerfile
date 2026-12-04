FROM mcr.microsoft.com/dotnet/sdk:10.0@sha256:cf3f65c82e25016f002204a1940137934f5a368b4fa7084b6b744b08a4832eff AS build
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

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine@sha256:21c3f9798416cba4c0576a947c286231cb71ea2884896cb968253f5c9668f930
# a imagem alpine vem sem dados de cultura (a validação usa pt-BR)
# e sem fontes (a marca d'água é um texto)
RUN apk add --no-cache icu-libs icu-data-full fontconfig ttf-dejavu
ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "AcheiMinhaFoto.Api.dll"]
