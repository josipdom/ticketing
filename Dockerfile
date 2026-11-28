# One Dockerfile for every .NET service. docker-compose passes the project and assembly name.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG PROJECT
WORKDIR /src

COPY nuget.config Directory.Build.props Directory.Packages.props ./
COPY src/ src/
RUN dotnet publish "$PROJECT" -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0
ARG ASSEMBLY
ENV APP_ASSEMBLY=$ASSEMBLY
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["sh", "-c", "exec dotnet \"$APP_ASSEMBLY.dll\""]
