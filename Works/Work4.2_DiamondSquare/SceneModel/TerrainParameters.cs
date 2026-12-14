using System.ComponentModel;

namespace Work42.SceneModel;

/// <summary>Параметри генерації ландшафту Diamond-Square. Показуються у PropertyGrid.</summary>
public sealed class TerrainParameters
{
    [Category("01 Сітка")]
    [DisplayName("Розмір карти N (N×N)")]
    [Description("Кількість вершин на сторону. Вибір зі списку допустимих значень: N-1 — степінь двійки (32, 64, 128, 256, 512 або 1024). Неприпустимий розмір (наприклад 64) неможливо вибрати; його відхиляє перевірка генератора.")]
    [TypeConverter(typeof(MapSizeConverter))]
    public int MapSize { get; set; } = 65;

    [Category("01 Сітка")]
    [DisplayName("Ділянка, м")]
    [Description("Сторона квадратної ділянки у світових одиницях (метрах).")]
    public double TileSizeMeters { get; set; } = 256;

    [Category("02 Генерація")]
    [DisplayName("Початкова амплітуда, м")]
    [Description("Максимальне випадкове зміщення на першому рівні уточнення (рівень кутів → центр).")]
    public double StartAmplitude { get; set; } = 16;

    [Category("02 Генерація")]
    [DisplayName("Коефіцієнт спаду амплітуди")]
    [Description("Амплітуда множиться на це значення після завершення обох кроків кожного рівня. 0.5 — класичний варіант.")]
    public double AmplitudeDecay { get; set; } = 0.5;

    [Category("02 Генерація")]
    [DisplayName("Seed")]
    [Description("Початкове значення генератора випадкових чисел. Однаковий seed і параметри дають однакову карту.")]
    public int Seed { get; set; } = 2026;

    [Category("03 Контрольні режими")]
    [DisplayName("Нульові зміщення (плоска поверхня)")]
    [Description("Вимикає випадкові зміщення: очікується плоска поверхня при нульових кутах.")]
    public bool ZeroRandomOffsets { get; set; }

    [Category("03 Контрольні режими")]
    [DisplayName("Ручний приклад: кути 0;0;0;16")]
    [Description("Кути отримують значення (0; 0; 0; 16) замість нулів — контрольний ручний тест 5×5: центр 4 м, середини крайніх ребер 4/3 м.")]
    public bool ManualCornerPattern { get; set; }

    public TerrainParameters Clone() => new()
    {
        MapSize = MapSize,
        TileSizeMeters = TileSizeMeters,
        StartAmplitude = StartAmplitude,
        AmplitudeDecay = AmplitudeDecay,
        Seed = Seed,
        ZeroRandomOffsets = ZeroRandomOffsets,
        ManualCornerPattern = ManualCornerPattern,
    };
}
