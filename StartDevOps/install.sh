#!/bin/bash
# StartDevOps - Установка зависимостей

echo "╔══════════════════════════════════════════════╗"
echo "║      StartDevOps - Установка                 ║"
echo "╚══════════════════════════════════════════════╝"
echo ""

# Проверяем наличие .NET SDK
if ! command -v dotnet &> /dev/null; then
    echo "📦 Устанавливаем .NET 8.0 SDK..."
    sudo dnf install -y dotnet-sdk-8.0
fi

echo "✅ .NET SDK: $(dotnet --version)"

# Восстанавливаем NuGet пакеты
echo "📦 Восстановление NuGet пакетов..."
dotnet restore

echo ""
echo "✅ Установка завершена!"
echo "   Запустите: ./run.sh"
echo ""
