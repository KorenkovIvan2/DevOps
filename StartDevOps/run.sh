#!/bin/bash
# StartDevOps - Запуск приложения

echo "╔══════════════════════════════════════════════╗"
echo "║          StartDevOps - Запуск...             ║"
echo "╚══════════════════════════════════════════════╝"
echo ""

# Проверяем наличие .NET SDK
if ! command -v dotnet &> /dev/null; then
    echo "❌ .NET SDK не найден!"
    echo "Установите: sudo dnf install dotnet-sdk-8.0"
    exit 1
fi

echo "✅ .NET SDK: $(dotnet --version)"
echo ""

# Создаём рабочую директорию для ВМ
WORKSPACE="/tmp/vm-workspace"
if [ ! -d "$WORKSPACE" ]; then
    mkdir -p "$WORKSPACE"
    echo "📁 Создана рабочая директория: $WORKSPACE"
fi

# Восстанавливаем зависимости
echo "📦 Восстановление зависимостей..."
dotnet restore

echo ""
echo "🚀 Запуск StartDevOps..."
echo "   Откройте браузер: http://localhost:5000"
echo "   Для остановки: Ctrl+C"
echo ""

# Запускаем приложение
dotnet run --urls="http://0.0.0.0:5000"
