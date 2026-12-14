using System.Globalization;

namespace DiagnosticScene.SceneModel;

/// <summary>Ім'я єдиної підтримуваної команди журналу.</summary>
public static class JournalCommands
{
    public const string SetVelocity = "SET-VELOCITY";

    public static bool IsKnown(string command) =>
        string.Equals(command, SetVelocity, StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Один запис журналу: команда, що виконується ПЕРЕД переходом tick → tick+1.
/// Order визначає порядок кількох команд на одному кроці: виконуються
/// за зростанням Order, тому остання (найбільший Order) визначає кінцеву швидкість.
/// </summary>
public sealed class JournalEntry
{
    public long Tick { get; set; }
    public int Order { get; set; } = 1;
    public string Command { get; set; } = JournalCommands.SetVelocity;

    /// <summary>Значення команди; для SET-VELOCITY — нова швидкість, м/с.</summary>
    public double Value { get; set; }

    public string Describe() => string.Create(CultureInfo.InvariantCulture,
        $"tick={Tick:D4} order={Order} {Command} v={Value:+0.000;-0.000} м/с");
}

/// <summary>Помилка перевірки журналу або параметрів (зрозуміле повідомлення без часткового запуску).</summary>
public sealed class JournalValidationException : Exception
{
    public JournalValidationException(string message) : base(message) { }
}

/// <summary>
/// Перевірений журнал команд. Журнал — це сценарій: після скидання
/// він відтворюється заново з початкового стану, команда за командою.
/// </summary>
public sealed class CommandJournal
{
    private readonly List<JournalEntry> entries = [];
    private int cursor; // скільки записів уже відтворено з початку сценарію

    public IReadOnlyList<JournalEntry> Entries => entries;

    /// <summary>Відтворення йде від початку: журнальний курсор повертається на нуль.</summary>
    public void Rewind() => cursor = 0;

    public void Clear()
    {
        entries.Clear();
        cursor = 0;
    }

    public void Add(JournalEntry entry)
    {
        ValidateEntry(entry, entries);
        entries.Add(entry);
        entries.Sort(static (a, b) => a.Tick != b.Tick
            ? a.Tick.CompareTo(b.Tick)
            : a.Order.CompareTo(b.Order));
    }

    /// <summary>Перевірка одного запису: номер кроку, порядок, відомість команди, значення.</summary>
    public static void ValidateEntry(JournalEntry entry, IReadOnlyList<JournalEntry>? others = null)
    {
        if (entry.Tick < 0)
            throw new JournalValidationException(
                $"Неправильний номер кроку в журналі: tick={entry.Tick}. Номер кроку — невід'ємне ціле число.");
        if (entry.Order < 1)
            throw new JournalValidationException(
                $"Неправильний порядок команди: order={entry.Order}. Порядок починається з 1.");
        if (!JournalCommands.IsKnown(entry.Command))
            throw new JournalValidationException(
                $"Невідомий об'єкт у журналі: команда \"{entry.Command}\" не підтримується. " +
                $"Підтримана команда: {JournalCommands.SetVelocity}.");
        if (!double.IsFinite(entry.Value))
            throw new JournalValidationException(
                $"Некоректне значення команди: v={entry.Value} (м/с). Потрібне скінченне число.");
        if (others is not null)
        {
            foreach (var other in others)
            {
                if (ReferenceEquals(other, entry)) continue;
                if (other.Tick == entry.Tick && other.Order == entry.Order)
                    throw new JournalValidationException(
                        $"Повторна пара tick/order у журналі: tick={entry.Tick}, order={entry.Order}. " +
                        "Кожна команда на одному кроці має унікальний порядок.");
            }
        }
    }

    /// <summary>Повна перевірка журналу (під час завантаження): знаходить ПЕРШУ проблему.</summary>
    public static void ValidateAll(IReadOnlyList<JournalEntry> candidates)
    {
        var seen = new List<JournalEntry>(candidates.Count);
        foreach (var entry in candidates)
        {
            ValidateEntry(entry, seen);
            seen.Add(entry);
        }
    }

    /// <summary>
    /// Застосувати всі команди, належні до поточного кроку, ПЕРЕД переходом tick → tick+1.
    /// Команди виконуються за зростанням Order, тому на одному кроці дві
    /// SET-VELOCITY дають кінцеву швидкість команди з більшим Order.
    /// </summary>
    public string? ApplyPending(WorldState state)
    {
        string? description = null;
        while (cursor < entries.Count && entries[cursor].Tick <= state.Tick)
        {
            var entry = entries[cursor++];
            switch (entry.Command)
            {
                case JournalCommands.SetVelocity:
                    state.Velocity = entry.Value;
                    break;
            }
            description = entry.Describe();
        }
        return description;
    }
}
