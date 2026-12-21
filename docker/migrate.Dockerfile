FROM mcr.microsoft.com/dotnet/sdk:10.0
WORKDIR /src
COPY . .
RUN dotnet restore Momap.sln --locked-mode \
    && dotnet tool restore
ENTRYPOINT ["dotnet", "tool", "run", "dotnet-ef", "database", "update", "--project", "services/Momap.Infrastructure", "--startup-project", "services/Momap.Api", "--context", "MomapDbContext"]
