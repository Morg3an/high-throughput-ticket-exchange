FROM mcr.microsoft.com/dotnet/aspnet:8.0-alpine AS base
WORKDIR /app
EXPOSE 5200

FROM mcr.microsoft.com/dotnet/sdk:8.0-alpine AS build
WORKDIR /src
COPY ["src/TicketExchange.Worker/TicketExchange.Worker.csproj", "TicketExchange.Worker/"]
COPY ["src/TicketExchange.Shared/TicketExchange.Shared.csproj", "TicketExchange.Shared/"]
RUN dotnet restore "TicketExchange.Worker/TicketExchange.Worker.csproj"
COPY src/ .
RUN dotnet publish "TicketExchange.Worker/TicketExchange.Worker.csproj" -c Release -o /app/publish --no-restore

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:5200
ENTRYPOINT ["dotnet", "TicketExchange.Worker.dll"]
