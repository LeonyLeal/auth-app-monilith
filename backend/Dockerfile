FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["AuthApp.sln", "."]
COPY ["src/AuthApp.Api/AuthApp.Api.csproj", "src/AuthApp.Api/"]
COPY ["src/AuthApp.Application/AuthApp.Application.csproj", "src/AuthApp.Application/"]
COPY ["src/AuthApp.Domain/AuthApp.Domain.csproj", "src/AuthApp.Domain/"]
COPY ["src/AuthApp.Infrastructure/AuthApp.Infrastructure.csproj", "src/AuthApp.Infrastructure/"]
RUN dotnet restore "src/AuthApp.Api/AuthApp.Api.csproj"

COPY . .
RUN dotnet publish "src/AuthApp.Api/AuthApp.Api.csproj" --configuration Release --output /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
RUN mkdir -p /app/data
COPY --from=build /app/publish .
EXPOSE 8080
ENTRYPOINT ["dotnet", "AuthApp.Api.dll"]
