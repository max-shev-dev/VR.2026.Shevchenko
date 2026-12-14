namespace DiagnosticScene.SceneModel;

/// <summary>
/// Повний стан моделі світу. Це — ЄДИНИЙ источник істини про рух маркера:
/// відображення лише читає ці числа, тому повторний виклик відображення
/// не змінює координату. Стан достатній для продовження моделювання
/// з довільного моменту (крок, час, накопичувач і швидкість).
/// </summary>
public sealed class WorldState
{
    /// <summary>Позиція маркера вздовж осі X, м.</summary>
    public double X { get; set; }

    /// <summary>Швидкість маркера, м/с (може змінюватися командою SET-VELOCITY).</summary>
    public double Velocity { get; set; }

    /// <summary>Кількість завершених кроків моделювання.</summary>
    public long Tick { get; set; }

    /// <summary>Модельний час, с (сума всіх виконаних кроків h).</summary>
    public double ModelTime { get; set; }

    /// <summary>Залишок накопичувача часу, мкс (не вистачає на повний крок h).</summary>
    public double AccumulatorUs { get; set; }

    public WorldState Clone() => new()
    {
        X = X,
        Velocity = Velocity,
        Tick = Tick,
        ModelTime = ModelTime,
        AccumulatorUs = AccumulatorUs,
    };
}
