FROM node:22-bookworm-slim AS frontend
WORKDIR /src/front-end
COPY front-end/package.json front-end/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY front-end/index.html front-end/tsconfig.json front-end/vite.config.ts ./
COPY front-end/src/ ./src/
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS publish
WORKDIR /src
COPY backend/ ./backend/
RUN dotnet restore backend/SmartSociety.Api/SmartSociety.Api.csproj
RUN dotnet publish backend/SmartSociety.Api/SmartSociety.Api.csproj \
    --configuration Release --no-restore --output /out /p:UseAppHost=false
COPY --from=frontend /src/front-end/dist/ /out/wwwroot/

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=publish /out/ ./
USER $APP_UID
ENV ASPNETCORE_URLS=https://+:8443
EXPOSE 8443
ENTRYPOINT ["dotnet", "SmartSociety.Api.dll"]
