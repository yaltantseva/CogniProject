
FROM mcr.microsoft.com/dotnet/sdk:8.0-alpine AS build
WORKDIR /src

COPY ["Cogni/Cogni.csproj", "Cogni/"]
COPY ["Shared/Shared.csproj", "Shared/"]

RUN dotnet restore "Cogni/Cogni.csproj"

COPY . .
WORKDIR /src/Cogni
RUN dotnet publish "Cogni.csproj" -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0-alpine AS base
WORKDIR /app

RUN apk add --no-cache icu-libs
ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

FROM base AS final
WORKDIR /app

COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "Cogni.dll"]
