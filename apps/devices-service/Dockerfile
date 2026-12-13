# Build stage
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS builder

WORKDIR /src

COPY DevicesService.csproj ./
RUN dotnet restore

COPY . .
RUN dotnet publish -c Release -o /app --no-restore

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:9.0

WORKDIR /app

COPY --from=builder /app .

ENV ASPNETCORE_HTTP_PORTS=8082
EXPOSE 8082

CMD ["dotnet", "DevicesService.dll"]
