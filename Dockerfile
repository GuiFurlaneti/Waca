# Imagem de producao: a API entrega tambem o site, na mesma origem.
FROM node:24-alpine AS site
WORKDIR /site
COPY Waca.Web/package.json Waca.Web/package-lock.json ./
RUN npm ci
COPY Waca.Web/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api
WORKDIR /src
COPY . .
RUN dotnet publish Waca.Api/Waca.Api.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
# Biblioteca que o cliente do PostgreSQL tenta carregar ao conectar.
RUN apt-get update && apt-get install -y --no-install-recommends libgssapi-krb5-2 && rm -rf /var/lib/apt/lists/*
COPY --from=api /app ./
COPY --from=site /site/dist ./wwwroot
ENV ASPNETCORE_ENVIRONMENT=Production ASPNETCORE_HTTP_PORTS=10000
EXPOSE 10000
USER $APP_UID
ENTRYPOINT ["dotnet", "Waca.Api.dll"]
