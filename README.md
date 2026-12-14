# VR.2026.Shevchenko

Практичні роботи з дисципліни «Програмування у віртуальній реальності» (M3.PVR).
Виконавця: Шевченко М.О., група 631пст, ХАІ.

Технології: .NET 10, Windows Forms, OpenGL (пакет `K603.OpenGL`, локальне джерело `Package/`).
Архітектурний орієнтир — [VR.2026.Examples](https://github.com/se-khai-edu/VR.2026.Examples) (кафедра 603).

## Структура

| Папка | Робота |
|---|---|
| `Works/Work1.1_DiagnosticScene` | ПР №1.1. Діагностична сцена та відтворення стану |
| `Works/Work4.2_DiamondSquare` | ПР №4.2. Ландшафт методом Diamond-Square |

## Збірка та запуск

```bat
dotnet build PVR.slnx -c Release
dotnet run --project Works\Work1.1_DiagnosticScene
dotnet run --project Works\Work4.2_DiamondSquare
```

Пакет `K603.OpenGL` підключається з локального джерела `Package/` (файл `nuget.config`).
