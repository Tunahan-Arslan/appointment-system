# API image. Build from the repository root:
#   docker build -f src/AppointmentSystem.Api/Dockerfile .
# Used by docker-compose.yml; see the README ("Run with Docker").

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first, in its own layer, so it is cached until a project file changes.
COPY src/AppointmentSystem.Api/AppointmentSystem.Api.csproj src/AppointmentSystem.Api/
RUN dotnet restore src/AppointmentSystem.Api/AppointmentSystem.Api.csproj

COPY src/AppointmentSystem.Api/ src/AppointmentSystem.Api/
RUN dotnet publish src/AppointmentSystem.Api/AppointmentSystem.Api.csproj \
    --configuration Release --no-restore --output /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .

# Non-root user that the .NET images provide. The API listens on port 8080 (the image default).
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "AppointmentSystem.Api.dll"]
