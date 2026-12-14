namespace DiagnosticScene.SceneModel;

/// <summary>
/// Правила часу моделі: незалежний початковий стан, фіксований крок h
/// і ліміт кроків за один кадр відображення. Правила не знають ні про
/// OpenGL, ні про таймери — ними керує лише SimulationEngine.
/// </summary>
public sealed class SimulationRules
{
    /// <summary>Фіксований крок h = 0.02 с (варіант підрозділу 1.5), у мікросекундах.</summary>
    public const double DefaultStepTimeUs = 20_000;

    public const double DefaultInitialX = 0.0;
    public const double DefaultInitialVelocity = 2.0;
    public const int DefaultMaxStepsPerFrame = 4;

    public double InitialX { get; set; } = DefaultInitialX;
    public double InitialVelocity { get; set; } = DefaultInitialVelocity;

    /// <summary>Тривалість одного модельного кроку, мкс. Завжди &gt; 0 і скінченна.</summary>
    public double StepTimeUs { get; set; } = DefaultStepTimeUs;

    /// <summary>Максимальна кількість кроків моделі за один кадр (захист від перевантаження).</summary>
    public int MaxStepsPerFrame { get; set; } = DefaultMaxStepsPerFrame;

    /// <summary>Перехід тривалістю h у секундах — саме він застосовується у формулі x += v·h.</summary>
    public double StepSeconds => StepTimeUs / 1_000_000.0;

    /// <summary>Незалежний початковий стан: той самий сценарій завжди починається однаково.</summary>
    public WorldState CreateInitialState() => new()
    {
        X = InitialX,
        Velocity = InitialVelocity,
        Tick = 0,
        ModelTime = 0,
        AccumulatorUs = 0,
    };
}
