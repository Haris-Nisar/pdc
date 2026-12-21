#!/bin/bash
set -eu
dotnet publish Desktop -c Release -r win-x64 --self-contained true -o Build/Windows -p:PublishSingleFile=false -p:IncludeNativeLibrariesForSelfExtract=true
dotnet publish Worker -c Release -r win-x64 --self-contained true -o Build/Windows/MPI -p:PublishSingleFile=false -p:IncludeNativeLibrariesForSelfExtract=true
