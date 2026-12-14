using System.Text.Json;
using System.Text.Json.Serialization;
using DiagnosticScene.SceneModel;

namespace DiagnosticScene.Persistence;

/// <summary>
/// Файл сцени: параметри правил часу, проміжок кадру демонстрації
/// та повний журнал команд. Сериализация JSON з інваріантною культурою.
/// </summary>
public sealed class SceneFileData
{
    public double InitialX { get; set; }
    public double InitialVelocity { get; set; }
    public double StepTimeUs { get; set; }
    public int MaxStepsPerFrame { get; set; }
    public double FrameIntervalUs { get; set; }
    public List<JournalEntry> Journal { get; set; } = [];
}

/// <summary>Помилка файлу сцени: повідомлення користувачеві без часткового запуску.</summary>
public sealed class SceneFileException : Exception
{
    public SceneFileException(string message) : base(message) { }
}

public static class SceneFile
{
    private static readonly JsonSerializerOptions options = new()
    {
        WriteIndented = true,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    public static void Save(string path, SimulationRules rules, double frameIntervalUs, CommandJournal journal)
    {
        var data = new SceneFileData
        {
            InitialX = rules.InitialX,
            InitialVelocity = rules.InitialVelocity,
            StepTimeUs = rules.StepTimeUs,
            MaxStepsPerFrame = rules.MaxStepsPerFrame,
            FrameIntervalUs = frameIntervalUs,
            Journal = [.. journal.Entries.Select(e => new JournalEntry
            {
                Tick = e.Tick, Order = e.Order, Command = e.Command, Value = e.Value,
            })],
        };
        File.WriteAllText(path, JsonSerializer.Serialize(data, options));
    }

    /// <summary>
    /// Завантажити і ПОВНІСТЮ перевірити файл. Будь-яка проблема —
    /// виняток зі зрозумілим повідомленням; частковий запуск неможливий,
    /// бо перевірка виконується до зміни жодного об'єкта сцени.
    /// </summary>
    public static SceneFileData Load(string path)
    {
        SceneFileData? data;
        try
        {
            data = JsonSerializer.Deserialize<SceneFileData>(File.ReadAllText(path), options);
        }
        catch (Exception error) when (error is JsonException or IOException)
        {
            throw new SceneFileException($"Файл сцени пошкоджено або його не вдалося прочитати: {error.Message}");
        }
        if (data is null)
            throw new SceneFileException("Файл сцени порожній: немає параметрів для запуску.");

        Validate(data);
        return data;
    }

    /// <summary>Некоректний крок часу, неправильні номери кроків, повторні пари
    /// tick/order, невідомий об'єкт — усе перевіряється до запуску.</summary>
    private static void Validate(SceneFileData data)
    {
        if (!double.IsFinite(data.StepTimeUs) || data.StepTimeUs <= 0)
            throw new SceneFileException(
                $"Некоректний крок часу h = {data.StepTimeUs} мкс. Потрібне додатне скінченне значення (контроль: 20000 мкс = 0.02 с).");
        if (data.MaxStepsPerFrame < 1)
            throw new SceneFileException(
                $"Некоректний ліміт кроків за кадр: maxSteps = {data.MaxStepsPerFrame}. Потрібне ціле число ≥ 1.");
        if (!double.IsFinite(data.InitialX) || !double.IsFinite(data.InitialVelocity))
            throw new SceneFileException(
                $"Некоректний початковий стан: x0 = {data.InitialX}, v0 = {data.InitialVelocity}. Потрібні скінченні числа.");
        if (data.FrameIntervalUs < 0)
            throw new SceneFileException(
                $"Некоректний проміжок кадру: {data.FrameIntervalUs} мкс. Потрібне невід'ємне число.");

        CommandJournal.ValidateAll(data.Journal);
    }
}
