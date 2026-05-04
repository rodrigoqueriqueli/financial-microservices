FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy solution and project files
COPY ["FinancialSystem.sln", "."]
COPY ["src/Contracts/Contracts.csproj", "src/Contracts/"]
COPY ["src/TransactionService/TransactionService.csproj", "src/TransactionService/"]

# Restore dependencies
RUN dotnet restore "FinancialSystem.sln"

# Copy all source code
COPY . .

# Build
RUN dotnet build "src/TransactionService/TransactionService.csproj" -c Release -o /app/build

# Publish
FROM build AS publish
RUN dotnet publish "src/TransactionService/TransactionService.csproj" -c Release -o /app/publish

# Runtime image
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=publish /app/publish .
EXPOSE 8081
ENTRYPOINT ["dotnet", "TransactionService.dll"]
