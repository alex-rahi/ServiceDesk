FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props nuget.config ./
COPY application/shared/ServiceDesk.Domain/ application/shared/ServiceDesk.Domain/
COPY application/shared/ServiceDesk.Data/ application/shared/ServiceDesk.Data/
COPY application/api/ application/api/
RUN dotnet publish application/api/ServiceDesk.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
USER root
# Apply the base image's security updates, then let OpenShift run as an arbitrary non-root UID in group 0.
RUN apt-get update \
    && apt-get upgrade -y --no-install-recommends \
    && rm -rf /var/lib/apt/lists/* \
    && chgrp -R 0 /app \
    && chmod -R g=u /app
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    HOME=/tmp \
    DOTNET_BUNDLE_EXTRACT_BASE_DIR=/tmp \
    ASPNETCORE_TEMP=/tmp
EXPOSE 8080
USER 1001
ENTRYPOINT ["dotnet", "ServiceDesk.Api.dll"]
