namespace DiagnosticScene.SceneModel;

/// <summary>Режим виконання сцени, показаний у HUD.</summary>
public enum RunMode
{
    /// <summary>Кадри надходять, накопичувач наповнюється, кроки виконуються.</summary>
    Running,

    /// <summary>Кадри не виконують кроків; камеру можна змінювати, підписи нерухомі.</summary>
    Paused,
}

/// <summary>
/// Власна реалізація фіксованого кроку з накопичувачем (Nystrom, Game Loop).
/// Модель знає проміжок кадру лише як число мкс: жодних залежностей
/// від відображення чи таймера. Це дозволяє відтворити будь-який кадр
/// детерміновано (у тому числі перевантажений кадр).
/// </summary>
public sealed class SimulationEngine
{
    private readonly SimulationRules rules;
    private readonly CommandJournal journal;

    public SimulationEngine(SimulationRules rules, CommandJournal journal)
    {
        this.rules = rules;
        this.journal = journal;
        State = rules.CreateInitialState();
    }

    /// <summary>Поточний стан світу. Відображення його лише читає.</summary>
    public WorldState State { get; private set; }

    /// <summary>Останнє повідомлення для HUD (розворот, перевантаження, скидання тощо).</summary>
    public string? Message { get; set; }

    /// <summary>Скільки кроків виконав останній кадр.</summary>
    public int LastFrameSteps { get; private set; }

    /// <summary>true, якщо в останньому кадрі залишок накопичувача було відкинуто.</summary>
    public bool LastFrameDroppedRemainder { get; private set; }

    /// <summary>Виконати РІВНО один перехід моделі: команди журналу — перед переходом.</summary>
    public void ExecuteStep()
    {
        var applied = journal.ApplyPending(State);
        if (applied is not null)
            Message = $"Перед переходом {State.Tick}→{State.Tick + 1} застосовано команду журналу: {applied}";

        State.X += State.Velocity * rules.StepSeconds;   // формула (1.1): x += v·h
        State.Tick++;
        State.ModelTime += rules.StepSeconds;
        LastFrameSteps = 1;
        LastFrameDroppedRemainder = false;
    }

    /// <summary>
    /// Один кадр відображення: додати проміжок кадру до накопичувача і
    /// виконати стільки повних кроків h, скільки вміщується, але не більше
    /// MaxStepsPerFrame. Якщо проміжок завеликий — пауза, повідомлення
    /// і відкидання залишку накопичувача (захист від «спіралі смерті»).
    /// </summary>
    public void AdvanceFrame(double frameIntervalUs)
    {
        if (!double.IsFinite(frameIntervalUs) || frameIntervalUs <= 0) return;

        State.AccumulatorUs += frameIntervalUs;
        int executed = 0;
        while (State.AccumulatorUs >= rules.StepTimeUs)
        {
            if (executed >= rules.MaxStepsPerFrame)
            {
                // Перевантаження: виконано maxSteps оновлень — далі не встигаємо.
                double dropped = State.AccumulatorUs;
                State.AccumulatorUs = 0;
                LastFrameSteps = executed;
                LastFrameDroppedRemainder = true;
                Message = $"ПЕРЕВАНТАЖЕННЯ: виконано {executed} кроків за кадр (maxSteps={rules.MaxStepsPerFrame}), " +
                          $"залишок накопичувача {dropped:0} мкс відкинуто, виконання зупинено.";
                return;
            }
            ExecuteStep();
            State.AccumulatorUs -= rules.StepTimeUs;
            executed++;
        }
        LastFrameSteps = executed;
        LastFrameDroppedRemainder = false;
    }

    /// <summary>
    /// Скидання: відновлюється незалежний початковий стан, а журнал
    /// відтворюється заново — той самий сценарій дає ті самі числа.
    /// </summary>
    public void Reset()
    {
        State = rules.CreateInitialState();
        journal.Rewind();
        LastFrameSteps = 0;
        LastFrameDroppedRemainder = false;
        Message = "Скидання: відновлено початковий стан (x=0, v=+2, tick=0), журнал буде відтворено заново.";
    }

    /// <summary>Замінити правила (після завантаження файлу) і почати з початкового стану.</summary>
    public void ReplaceRules(SimulationRules newRules, CommandJournal newJournal)
    {
        rules.InitialX = newRules.InitialX;
        rules.InitialVelocity = newRules.InitialVelocity;
        rules.StepTimeUs = newRules.StepTimeUs;
        rules.MaxStepsPerFrame = newRules.MaxStepsPerFrame;
        State = rules.CreateInitialState();
        LastFrameSteps = 0;
        LastFrameDroppedRemainder = false;
        Message = "Завантажено параметри та журнал: запуск із початкового стану (tick=0).";
    }
}
