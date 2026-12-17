FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
USER root
RUN apt-get update && apt-get install -y --no-install-recommends fonts-dejavu-core curl && rm -rf /var/lib/apt/lists/* \
    && mkdir -p /app/uploads && chown -R $APP_UID:$APP_UID /app/uploads
USER $APP_UID
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["src/Comments.Api/Comments.Api.csproj", "src/Comments.Api/"]
COPY ["src/Comments.Application/Comments.Application.csproj", "src/Comments.Application/"]
COPY ["src/Comments.Domain/Comments.Domain.csproj", "src/Comments.Domain/"]
COPY ["src/Comments.Infrastructure/Comments.Infrastructure.csproj", "src/Comments.Infrastructure/"]
RUN dotnet restore "src/Comments.Api/Comments.Api.csproj"
COPY src/ src/
WORKDIR "/src/src/Comments.Api"
RUN dotnet build "Comments.Api.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "Comments.Api.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Comments.Api.dll"]
