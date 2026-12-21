
FROM mcr.microsoft.com/dotnet/sdk:8.0-alpine AS build
WORKDIR /src

COPY ["ChatService/ChatService.csproj", "ChatService/"]
COPY ["Shared/Shared.csproj", "Shared/"]

RUN dotnet restore "ChatService/ChatService.csproj"

COPY . .
WORKDIR /src/ChatService
RUN dotnet publish "ChatService.csproj" -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0-alpine AS base
WORKDIR /app

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

FROM base AS final
WORKDIR /app

COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "ChatService.dll"]
