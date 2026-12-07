FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY ["Heteroboxd.Shared/Heteroboxd.Shared.csproj", "Heteroboxd.Shared/"]
COPY ["Heteroboxd.Wrapping/Heteroboxd.Wrapping.csproj", "Heteroboxd.Wrapping/"]
RUN dotnet restore "Heteroboxd.Wrapping/Heteroboxd.Wrapping.csproj"

COPY ["Heteroboxd.Shared/", "Heteroboxd.Shared/"]
COPY ["Heteroboxd.Wrapping/", "Heteroboxd.Wrapping/"]
RUN dotnet publish "Heteroboxd.Wrapping/Heteroboxd.Wrapping.csproj" -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:9.0
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Heteroboxd.Wrapping.dll"]
