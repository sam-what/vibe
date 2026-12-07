# ---------- Этап сборки ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Копируем только csproj сначала, чтобы кэшировать restore NuGet
COPY ScheduleApp.sln .
COPY src/Shared/ScheduleApp.Shared.csproj src/Shared/
COPY src/Parser/ScheduleApp.Parser.csproj src/Parser/
COPY src/TelegramBot/ScheduleApp.TelegramBot.csproj src/TelegramBot/

RUN dotnet restore src/TelegramBot/ScheduleApp.TelegramBot.csproj

# Копируем весь исходный код
COPY . .

# Публикуем TelegramBot
WORKDIR /src/src/TelegramBot
RUN dotnet publish ScheduleApp.TelegramBot.csproj -c Release -o /app/publish

# ---------- Этап runtime ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish .

# Railway передаёт порт через переменную PORT; по умолчанию 8080
ENV ASPNETCORE_URLS=http://+:${PORT:-8080}

ENTRYPOINT ["dotnet", "ScheduleApp.TelegramBot.dll"]
