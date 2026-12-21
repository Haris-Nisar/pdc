FROM mcr.microsoft.com/dotnet/sdk:8.0-bookworm-slim AS build
WORKDIR /src
COPY Core Core
COPY Worker Worker
COPY Web Web
RUN dotnet publish Web -c Release -o /out && dotnet publish Worker -c Release -o /out/MPI
FROM mcr.microsoft.com/dotnet/aspnet:8.0-bookworm-slim
RUN apt-get update && apt-get install -y --no-install-recommends openmpi-bin libopenmpi3 && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /out .
ENV ASPNETCORE_URLS=http://+:7860 UCX_VFS_ENABLE=n HOME=/tmp
USER 1000
EXPOSE 7860
ENTRYPOINT ["dotnet","Web.dll"]
