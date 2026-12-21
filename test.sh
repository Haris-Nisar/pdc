#!/bin/bash
set -eu
export UCX_VFS_ENABLE=n
mkdir -p Build
dotnet build Tests -c Release
dotnet publish Worker -c Release -o Tests/bin/Release/net8.0/MPI
dotnet Tests/bin/Release/net8.0/Tests.dll --mpi
