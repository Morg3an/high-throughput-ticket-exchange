FROM mcr.microsoft.com/dotnet/aspnet:8.0-alpine AS base
WORKDIR /app
EXPOSE 5100

FROM mcr.microsoft.com/dotnet/sdk:8.0-alpine AS build
WORKDIR /src
COPY ["src/TicketExchange.Api/TicketExchange.Api.csproj", "TicketExchange.Api/"]
COPY ["src/TicketExchange.Shared/TicketExchange.Shared.csproj", "TicketExchange.Shared/"]
RUN dotnet restore "TicketExchange.Api/TicketExchange.Api.csproj"
COPY src/ .
RUN dotnet publish "TicketExchange.Api/TicketExchange.Api.csproj" -c Release -o /app/publish --no-restore

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:5100
ENTRYPOINT ["dotnet", "TicketExchange.Api.dll"]
