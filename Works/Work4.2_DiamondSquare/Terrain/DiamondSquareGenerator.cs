namespace Work42.Terrain;

/// <summary>Результат генерації: карта висот і діагностика заповнення.</summary>
public sealed class DiamondSquareResult
{
    /// <summary>Карта висот [x, z] у метрах; індекс від 0 до N-1.</summary>
    public required double[,] Heights { get; init; }

    /// <summary>Маски заповнення після кожного рівня уточнення (true — значення вже визначене).</summary>
    public required IReadOnlyList<bool[,]> LevelMasks { get; init; }

    /// <summary>Скільки разів комірка записувалася повторно (контрольна діагностика; очікується 0).</summary>
    public required int Overwrites { get; init; }

    /// <summary>Час генерації, мс.</summary>
    public required double GenerationMilliseconds { get; init; }

    /// <summary>Кількість рівнів уточнення (log2(N-1)).</summary>
    public required int LevelCount { get; init; }

    public double MinHeight { get; private set; }
    public double MaxHeight { get; private set; }
    public int Size => Heights.GetLength(0);

    public static DiamondSquareResult Finish(double[,] heights, IReadOnlyList<bool[,]> masks,
        int overwrites, double milliseconds)
    {
        double min = double.PositiveInfinity, max = double.NegativeInfinity;
        foreach (double h in heights) { min = Math.Min(min, h); max = Math.Max(max, h); }
        return new DiamondSquareResult
        {
            Heights = heights,
            LevelMasks = masks,
            Overwrites = overwrites,
            GenerationMilliseconds = milliseconds,
            LevelCount = masks.Count,
            MinHeight = min == double.PositiveInfinity ? 0 : min,
            MaxHeight = max == double.NegativeInfinity ? 0 : max,
        };
    }
}

/// <summary>
/// Власна реалізація Diamond-Square з відкритими межами.
/// Обидва кроки уточнення (diamond і square), зменшення амплітуди та перевірка
/// допустимого розміру виконуються тут, без готових генераторів.
/// </summary>
public static class DiamondSquareGenerator
{
    /// <summary>Повертає текст помилки параметрів або null, якщо параметри допустимі.</summary>
    public static string? Validate(int mapSize, double amplitude, double decay, double tileSize)
    {
        if (mapSize < 3)
            return $"Розмір карти {mapSize} неприпустимий: потрібно щонайменше 3 вершини (N-1 — степінь двійки, N ≥ 3).";
        int unit = mapSize - 1;
        if ((unit & (unit - 1)) != 0)
            return $"Розмір карти {mapSize} неприпустимий: N-1 = {unit} не є степенем двійки.";
        if (!double.IsFinite(tileSize) || tileSize <= 0)
            return $"Розмір ділянки {tileSize} неприпустимий: потрібне скінченне додатне число метрів.";
        if (!double.IsFinite(amplitude) || amplitude < 0)
            return $"Амплітуда {amplitude} неприпустима: потрібне скінченне невід'ємне число метрів.";
        if (!double.IsFinite(decay) || decay is < 0 or > 1)
            return $"Коефіцієнт спаду {decay} неприпустимий: потрібне число з діапазону [0; 1].";
        return null;
    }

    public static DiamondSquareResult Generate(SceneModel.TerrainParameters parameters)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        int n = parameters.MapSize;
        string? error = Validate(n, parameters.StartAmplitude, parameters.AmplitudeDecay, parameters.TileSizeMeters);
        if (error != null) throw new InvalidOperationException(error);

        int last = n - 1;
        var heights = new double[n, n];
        var filled = new bool[n, n];
        int overwrites = 0;
        // NaN-ініціалізація дозволяє виявити читання ще не обчисленого відліку.
        for (int x = 0; x < n; x++)
            for (int z = 0; z < n; z++)
                heights[x, z] = double.NaN;

        // Початкові кути задаються явно.
        if (parameters.ManualCornerPattern)
        {
            heights[0, 0] = 0;
            heights[last, 0] = 0;
            heights[0, last] = 0;
            heights[last, last] = 16;
        }
        else
        {
            heights[0, 0] = heights[last, 0] = heights[0, last] = heights[last, last] = 0;
        }
        filled[0, 0] = filled[last, 0] = filled[0, last] = filled[last, last] = true;

        var random = new Random(parameters.Seed);
        var levelMasks = new List<bool[,]>();

        double amplitude = parameters.StartAmplitude;
        for (int step = last; step > 1; step /= 2)
        {
            int half = step / 2;
            DiamondStep(heights, filled, half, step, last, random, amplitude, parameters.ZeroRandomOffsets, ref overwrites);
            SquareStep(heights, filled, half, step, last, random, amplitude, parameters.ZeroRandomOffsets, ref overwrites);
            amplitude *= parameters.AmplitudeDecay; // спад лише після обох кроків рівня
            levelMasks = AppendMask(levelMasks, filled, n);
        }

        // Усі позиції мають бути визначені рівно один раз.
        for (int x = 0; x < n; x++)
            for (int z = 0; z < n; z++)
                if (double.IsNaN(heights[x, z]))
                    throw new InvalidOperationException($"Позиція ({x}; {z}) залишилась невизначеною після генерації.");

        stopwatch.Stop();
        return DiamondSquareResult.Finish(heights, levelMasks, overwrites, stopwatch.Elapsed.TotalMilliseconds);
    }

    /// <summary>Diamond-крок: центри квадратів поточного рівня як середнє чотирьох кутів плюс зміщення.</summary>
    private static void DiamondStep(double[,] h, bool[,] filled, int half, int step, int last,
        Random random, double amplitude, bool zeroOffsets, ref int overwrites)
    {
        for (int x = half; x <= last - half; x += step)
            for (int z = half; z <= last - half; z += step)
            {
                double sum = h[x - half, z - half] + h[x + half, z - half]
                           + h[x - half, z + half] + h[x + half, z + half];
                if (double.IsNaN(sum))
                    throw new InvalidOperationException($"Diamond-крок ({x}; {z}): кут ще не обчислений.");
                Write(h, filled, x, z, sum * 0.25 + Offset(random, amplitude, zeroOffsets), ref overwrites);
            }
    }

    /// <summary>
    /// Square-крок: середини ребер ромбів. Початковий індекс рядка чергується,
    /// спільна середина ребра обчислюється один раз, на межі усереднюються три сусіди.
    /// </summary>
    private static void SquareStep(double[,] h, bool[,] filled, int half, int step, int last,
        Random random, double amplitude, bool zeroOffsets, ref int overwrites)
    {
        for (int x = 0; x <= last; x += half)
        {
            bool oddColumn = x / half % 2 == 1;
            for (int z = oddColumn ? 0 : half; z <= last; z += step)
            {
                double sum = 0;
                int count = 0;
                Collect(h, x - half, z, last, ref sum, ref count);
                Collect(h, x + half, z, last, ref sum, ref count);
                Collect(h, x, z - half, last, ref sum, ref count);
                Collect(h, x, z + half, last, ref sum, ref count);
                if (count == 0)
                    throw new InvalidOperationException($"Square-крок ({x}; {z}): немає визначених сусідів.");
                Write(h, filled, x, z, sum / count + Offset(random, amplitude, zeroOffsets), ref overwrites);
            }
        }
    }

    /// <summary>Додає наявного сусіда до суми; невизначений внутрішній сусід — помилка.</summary>
    private static void Collect(double[,] h, int x, int z, int last, ref double sum, ref int count)
    {
        if (x < 0 || x > last || z < 0 || z > last) return; // відкрита межа: сусіда просто не існує
        double value = h[x, z];
        if (double.IsNaN(value))
            throw new InvalidOperationException($"Square-крок ({x}; {z}): внутрішній сусід ({x}; {z}) ще не визначений.");
        sum += value;
        count++;
    }

    private static void Write(double[,] h, bool[,] filled, int x, int z, double value, ref int overwrites)
    {
        if (filled[x, z]) overwrites++;
        h[x, z] = value;
        filled[x, z] = true;
    }

    private static double Offset(Random random, double amplitude, bool zeroOffsets) =>
        zeroOffsets ? 0 : (random.NextDouble() * 2 - 1) * amplitude;

    private static List<bool[,]> AppendMask(List<bool[,]> masks, bool[,] filled, int n)
    {
        var copy = new bool[n, n];
        Array.Copy(filled, copy, filled.Length);
        masks.Add(copy);
        return masks;
    }
}
