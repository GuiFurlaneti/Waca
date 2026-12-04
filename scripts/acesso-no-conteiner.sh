#!/usr/bin/env bash
# Executado DENTRO do contêiner do SDK .NET pelo definir-acesso.ps1.
set -e
mkdir /work
cd /src
tar --exclude=bin --exclude=obj --exclude=.git --exclude=.ferramentas --exclude=node_modules \
    --exclude=Waca.Web --exclude=docs -cf - . | tar -xf - -C /work
cd /work
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
echo "Compilando (cerca de 1 minuto)..."
dotnet build Waca.Api -c Release > /tmp/build.log || { cat /tmp/build.log; exit 1; }
exec dotnet Waca.Api/bin/Release/net10.0/Waca.Api.dll "$1"
