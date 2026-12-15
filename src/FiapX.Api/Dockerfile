FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY src/FiapX.Api/FiapX.Api.csproj ./FiapX.Api/
COPY src/FiapX.Domain/FiapX.Domain.csproj ./FiapX.Domain/
COPY src/FiapX.Application/FiapX.Application.csproj ./FiapX.Application/
COPY src/FiapX.Infrastructure/FiapX.Infrastructure.csproj ./FiapX.Infrastructure/
COPY src/FiapX.Worker/FiapX.Worker.csproj ./FiapX.Worker/
RUN dotnet restore ./FiapX.Api/FiapX.Api.csproj
RUN dotnet restore ./FiapX.Worker/FiapX.Worker.csproj
COPY src/FiapX.Api/ ./FiapX.Api/
COPY src/FiapX.Domain/ ./FiapX.Domain/
COPY src/FiapX.Application/ ./FiapX.Application/
COPY src/FiapX.Infrastructure/ ./FiapX.Infrastructure/
COPY src/FiapX.Worker/ ./FiapX.Worker/
RUN dotnet publish ./FiapX.Api/FiapX.Api.csproj -c Release -o /app/api && dotnet publish ./FiapX.Worker/FiapX.Worker.csproj -c Release -o /app/worker
FROM mcr.microsoft.com/dotnet/aspnet:8.0
RUN apt-get update && apt-get install -y --no-install-recommends ffmpeg && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app/api ./api
COPY --from=build /app/worker ./worker
RUN mkdir -p /data/uploads /data/outputs && chown -R $APP_UID:$APP_UID /data
USER $APP_UID
WORKDIR /app/api
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet"]
CMD ["FiapX.Api.dll"]
