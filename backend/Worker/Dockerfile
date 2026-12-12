FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY ["Worker/BdayFlow.Worker.csproj", "Worker/"]
COPY ["Application/BdayFlow.Application.csproj", "Application/"]
COPY ["Domain/BdayFlow.Domain.csproj", "Domain/"]
COPY ["Infrastructure/BdayFlow.Infrastructure.csproj", "Infrastructure/"]
RUN dotnet restore "Worker/BdayFlow.Worker.csproj"

COPY . .
RUN dotnet publish "Worker/BdayFlow.Worker.csproj" \
    -c $BUILD_CONFIGURATION \
    -o /app/publish \
    --no-restore \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
RUN apt-get update \
    && apt-get upgrade -y \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
COPY --from=build /app/publish .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "BdayFlow.Worker.dll"]
