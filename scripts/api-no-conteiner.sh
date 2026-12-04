#!/usr/bin/env bash
# Executado DENTRO do contêiner do SDK .NET pelo iniciar-waca.ps1 (modo padrão da API, sem depender do Windows).
# O repositório é montado somente leitura em /src; compila-se uma cópia em /work.
set -e
mkdir /work
cd /src
tar --exclude=bin --exclude=obj --exclude=.git --exclude=.ferramentas --exclude=node_modules \
    --exclude=Waca.Web --exclude=docs -cf - . | tar -xf - -C /work
cd /work
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
dotnet dev-certs https > /dev/null 2>&1 || true   # certificado de desenvolvimento do próprio contêiner
exec dotnet run --project Waca.Api -c Release --no-launch-profile
