FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy solution and project files
COPY ["FinancialSystem.sln", "."]
COPY ["src/Contracts/Contracts.csproj", "src/Contracts/"]
COPY ["src/PaymentService/PaymentService.csproj", "src/PaymentService/"]

# Restore dependencies
RUN dotnet restore "src/PaymentService/PaymentService.csproj"

# Copy all source code
COPY . .

# Build
RUN dotnet build "src/PaymentService/PaymentService.csproj" -c Release -o /app/build

# Publish
FROM build AS publish
RUN dotnet publish "src/PaymentService/PaymentService.csproj" -c Release -o /app/publish

# Runtime image
FROM mcr.microsoft.com/dotnet/aspnet:10.0
RUN apt-get update && apt-get install -y --no-install-recommends wget && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=publish /app/publish .
EXPOSE 8082
ENTRYPOINT ["dotnet", "PaymentService.dll"]
