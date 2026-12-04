#!/usr/bin/env bash
# Executado DENTRO do contêiner do SDK .NET pelo iniciar-waca.ps1 quando o dotnet-ef do Windows não consegue
# carregar o projeto (por exemplo, por política de Controle de Aplicativo). Aplica as migrations dos dois contextos
# no banco informado em ConnectionStrings__Identidade. Nada é aplicado automaticamente pela aplicação.
set -e
mkdir /work
cd /src
tar --exclude=bin --exclude=obj --exclude=.git --exclude=.ferramentas --exclude=node_modules \
    --exclude=Waca.Web --exclude=docs -cf - . | tar -xf - -C /work
cd /work
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
dotnet restore Waca.Infrastructure > /dev/null
dotnet tool install dotnet-ef --version 10.0.15 --tool-path /tools > /dev/null
for contexto in WacaIdentidadeDbContext WacaDbContext; do
  /tools/dotnet-ef database update \
    --project Waca.Infrastructure/Waca.Infrastructure.csproj \
    --context "$contexto" \
    --connection "$ConnectionStrings__Identidade"
done
