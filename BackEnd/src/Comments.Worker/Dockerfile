FROM mcr.microsoft.com/dotnet/runtime:11.0 AS base
USER $APP_UID
WORKDIR /app

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["src/Comments.Worker/Comments.Worker.csproj", "src/Comments.Worker/"]
COPY ["src/Comments.Infrastructure/Comments.Infrastructure.csproj", "src/Comments.Infrastructure/"]
COPY ["src/Comments.Application/Comments.Application.csproj", "src/Comments.Application/"]
COPY ["src/Comments.Domain/Comments.Domain.csproj", "src/Comments.Domain/"]
RUN dotnet restore "src/Comments.Worker/Comments.Worker.csproj"
COPY src/ src/
WORKDIR "/src/src/Comments.Worker"
RUN dotnet build "Comments.Worker.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "Comments.Worker.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Comments.Worker.dll"]
