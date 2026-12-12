FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY ["API/BdayFlow.API.csproj", "API/"]
COPY ["Application/BdayFlow.Application.csproj", "Application/"]
COPY ["Domain/BdayFlow.Domain.csproj", "Domain/"]
COPY ["Infrastructure/BdayFlow.Infrastructure.csproj", "Infrastructure/"]
RUN dotnet restore "API/BdayFlow.API.csproj"

COPY . .
RUN dotnet publish "API/BdayFlow.API.csproj" \
    -c $BUILD_CONFIGURATION \
    -o /app/publish \
    --no-restore \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app
RUN apt-get update \
    && apt-get upgrade -y \
    && rm -rf /var/lib/apt/lists/*
COPY --from=build /app/publish .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "BdayFlow.API.dll"]