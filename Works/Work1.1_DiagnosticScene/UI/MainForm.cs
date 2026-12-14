using DiagnosticScene.Persistence;
using DiagnosticScene.Rendering;
using DiagnosticScene.SceneModel;
using static OpenGL.GLU;

namespace DiagnosticScene.UI;

/// <summary>
/// Головна форма діагностичної сцени: керування часом (пауза, один крок,
/// скидання), журнал команд, збереження/завантаження та демонстрації
/// контрольних станів. Камера — похідні дані відображення: її зміна
/// не впливає на стан моделі.
/// </summary>
public sealed partial class MainForm : Form
{
    private readonly SimulationRules rules = new();
    private readonly CommandJournal journal = new();
    private readonly SimulationEngine engine;

    private readonly SceneRenderer sceneRenderer = new();
    private readonly HudView hud = new();
    private readonly List<string> demoNotes = [];

    private RunMode mode = RunMode.Paused;
    private double frameIntervalUs = 10_000;

    private readonly System.Windows.Forms.Timer frameTimer;
    private readonly ListBox journalList;
    private readonly NumericUpDown numFrameInterval;
    private readonly NumericUpDown numMaxSteps;
    private readonly NumericUpDown numTargetTick;
    private readonly OpenGL.glView glView;

    // ----- орбітальна камера (похідні дані відображення) ----------------
    private const double TargetX = 1.5, TargetY = 0.1, TargetZ = 0;
    private double cameraAzimuth = 118;
    private double cameraElevation = 21;
    private double cameraDistance = 6.0;
    private Point? lastMouse;

    public MainForm()
    {
        Text = "ПР 1.1 — Діагностична сцена та відтворення стану";
        ClientSize = new Size(1280, 760);
        StartPosition = FormStartPosition.Manual;
        WindowState = FormWindowState.Maximized;

        // Початковий сценарій: розворот швидкості перед переходом 50 → 51.
        journal.Add(new JournalEntry { Tick = 50, Order = 1, Command = JournalCommands.SetVelocity, Value = -2 });
        engine = new SimulationEngine(rules, journal);

        var view = new OpenGL.glView
        {
            Dock = DockStyle.Fill,
            Font = new Font("Arial", 9f),
        };
        glView = view;
        view.RenderContextCreated += (_, _) => TextOut.Create(view, view.Font);
        view.RenderContextReleasing += (_, _) => TextOut.Destroy();
        view.Paint += GlViewPaint;
        view.Resize += (_, _) => view.Invalidate();
        view.MouseDown += ViewMouseDown;
        view.MouseMove += ViewMouseMove;
        view.MouseUp += (_, _) => lastMouse = null;
        view.MouseWheel += ViewMouseWheel;

        var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel2 };
        split.Panel1.Controls.Add(view);
        split.SplitterDistance = Math.Max(200, ClientSize.Width - 430);

        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            Padding = new Padding(10),
            WrapContents = false,
            AutoScroll = true,
            Width = 400,
        };

        panel.Controls.Add(Section("Час моделі (h = 0.02 с, накопичувач)"));
        panel.Controls.Add(Button("Запуск / пауза (Пробіл)", _ => ToggleRunPause()));
        panel.Controls.Add(Button("Один крок (Enter) — залишає паузу", _ => SingleStep()));
        panel.Controls.Add(Button("Скидання (Esc) — початковий стан і повтор журналу", _ => ResetAll()));
        numFrameInterval = Number(10_000, 0, 2_000_000, 1000);
        numMaxSteps = Number(rules.MaxStepsPerFrame, 1, 100, 1);
        numFrameInterval.ValueChanged += (_, _) => frameIntervalUs = (double)numFrameInterval.Value;
        numMaxSteps.ValueChanged += (_, _) =>
        {
            if (numMaxSteps.Value >= 1) rules.MaxStepsPerFrame = (int)numMaxSteps.Value;
            glView.Invalidate();
        };
        panel.Controls.Add(Row("Проміжок кадру, мкс:", numFrameInterval, "maxSteps/кадр:", numMaxSteps));
        panel.Controls.Add(Note("Кадр додає проміжок до накопичувача; крок виконується, поки накопичувач ≥ h."));

        panel.Controls.Add(Section("Демонстрації контрольних станів"));
        panel.Controls.Add(Button("Демо 1: один перехід (приріст 0.04 м)", _ => DemoTransition()));
        panel.Controls.Add(Button("Демо 2: кадри 12000/18000/10000 мкс → 0.08 м", _ => DemoAccumulator()));
        numTargetTick = Number(25, 0, 100000, 1);
        panel.Controls.Add(Row("Рух до tick =", numTargetTick,
            Button("Старт", _ => RunToTick((long)numTargetTick.Value))));
        panel.Controls.Add(Button("Перевантаження: кадр 1 000 000 мкс (maxSteps = 4)", _ => DemoOverrun()));

        panel.Controls.Add(Section("Журнал команд (розворот на tick=50)"));
        panel.Controls.Add(Button("SET-VELOCITY v = −2 на поточному tick (розворот)", _ => AddReversal()));
        journalList = new ListBox
        {
            Width = 360,
            Height = 110,
            Font = new Font("Consolas", 9f),
        };
        panel.Controls.Add(journalList);
        panel.Controls.Add(Note("Команди виконуються перед переходом tick → tick+1; порядок задає order."));

        panel.Controls.Add(Section("Параметри та журнал"));
        panel.Controls.Add(Row(
            Button("Зберегти", _ => SaveScene()),
            Button("Завантажити", _ => LoadScene())));

        split.Panel2.Controls.Add(panel);
        Controls.Add(split);

        frameTimer = new System.Windows.Forms.Timer { Interval = 30 };
        frameTimer.Tick += (_, _) =>
        {
            if (mode == RunMode.Running) engine.AdvanceFrame(frameIntervalUs);
            view.Invalidate();
        };

        RefreshJournalList();

        frameTimer.Start();
    }

    /// <summary>Автоматичні демонстрації запускаються після появи вікна,
    /// щоб контрольні знімки мали готовий кадр, а діалоги мали власника.</summary>
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        var demo = Environment.GetCommandLineArgs()
            .Select(a => a.StartsWith("--demo=") ? a["--demo=".Length..] : null)
            .FirstOrDefault(a => a is not null);
        ApplyDemoArgument(demo);
    }

    // ----- відображення ---------------------------------------------------

    private void GlViewPaint(object? sender, PaintEventArgs e)
    {
        int width = glView.ClientSize.Width;
        int height = glView.ClientSize.Height;
        ApplyCamera(width, height);
        sceneRenderer.Draw(engine.State, width, height);
        hud.Notes = demoNotes;
        hud.Draw(engine.State, rules, mode, engine.Message, width, height, glView.Font);
    }

    // ----- керування часом ------------------------------------------------

    private void ToggleRunPause()
    {
        if (mode == RunMode.Running)
        {
            mode = RunMode.Paused;
            engine.Message = $"Пауза на tick={engine.State.Tick}: камеру можна змінювати, підписана позиція нерухома.";
        }
        else
        {
            mode = RunMode.Running;
            engine.Message = $"Рух: кадр +{frameIntervalUs:0} мкс, кроки поки накопичувач ≥ {rules.StepTimeUs:0} мкс.";
        }
        glView.Invalidate();
    }

    /// <summary>Один крок: рівно один перехід моделі, пауза зберігається.</summary>
    private void SingleStep()
    {
        mode = RunMode.Paused;
        var before = engine.State.Clone();
        engine.ExecuteStep();
        sceneRenderer.GhostX = before.X;
        demoNotes.Clear();
        demoNotes.Add($"Один крок: tick {before.Tick} → {engine.State.Tick}, " +
                      $"x {TextOut.Fixed(before.X)} → {TextOut.Fixed(engine.State.X)} м (пауза збережена).");
        glView.Invalidate();
    }

    /// <summary>Скидання: початковий стан, журнал відтворюється заново.</summary>
    private void ResetAll()
    {
        mode = RunMode.Paused;
        engine.Reset();
        sceneRenderer.GhostX = null;
        demoNotes.Clear();
        RefreshJournalList();
        glView.Invalidate();
    }

    private void RunToTick(long target)
    {
        mode = RunMode.Paused;
        while (engine.State.Tick < target) engine.ExecuteStep();
        sceneRenderer.GhostX = null;
        demoNotes.Clear();
        demoNotes.Add($"Контрольна позиція на tick={engine.State.Tick}: x = {TextOut.Fixed(engine.State.X)} м (пауза).");
        glView.Invalidate();
    }

    // ----- демонстрації контрольних станів --------------------------------

    /// <summary>Демо 1: незалежний початковий стан і один перехід; приріст 0.04 м.</summary>
    private void DemoTransition()
    {
        mode = RunMode.Paused;
        ResetAllSilently();
        var before = engine.State.Clone();
        engine.ExecuteStep();
        sceneRenderer.GhostX = before.X;
        double delta = engine.State.X - before.X;
        demoNotes.Add("Демо 1: один перехід моделі");
        demoNotes.Add($"до переходу: x = {TextOut.Fixed(before.X)} м (привид), tick = {before.Tick}");
        demoNotes.Add($"після переходу: x = {TextOut.Fixed(engine.State.X)} м, tick = {engine.State.Tick}");
        demoNotes.Add($"приріст Δx = v·h = {TextOut.Signed(engine.State.Velocity, 0)}·{rules.StepSeconds:0.00} = {TextOut.Fixed(delta)} м");
        demoNotes.Add("Повторний виклик відображення координату не змінює.");
        engine.Message = "Демо 1: приріст 0.04 м збігається з формулою (1.1).";
        glView.Invalidate();
    }

    /// <summary>Демо 2: накопичувач на кадрах 12000, 18000, 10000 мкс.</summary>
    private void DemoAccumulator()
    {
        mode = RunMode.Paused;
        ResetAllSilently();
        double[] intervals = [12_000, 18_000, 10_000];
        demoNotes.Add("Демо 2: накопичувач, кадри 12000/18000/10000 мкс (h = 20000 мкс)");
        for (int i = 0; i < intervals.Length; i++)
        {
            engine.AdvanceFrame(intervals[i]);
            demoNotes.Add($"кадр {i + 1}: +{intervals[i]:0} мкс → tick = {engine.State.Tick}, " +
                          $"залишок = {engine.State.AccumulatorUs:0} мкс, кроків = {engine.LastFrameSteps}");
        }
        demoNotes.Add($"Разом два переходи: tick = {engine.State.Tick}, підсумкова позиція x = {TextOut.Fixed(engine.State.X)} м.");
        engine.Message = "Демо 2: 12000+18000+10000 = 40000 мкс = два повні кроки h.";
        glView.Invalidate();
    }

    /// <summary>Демо перевантаження: окремий діагностичний запуск з надто великим проміжком.</summary>
    private void DemoOverrun()
    {
        mode = RunMode.Paused;
        ResetAllSilently();
        engine.AdvanceFrame(1_000_000);
        demoNotes.Add("Діагностичний запуск перевантаження: кадр = 1 000 000 мкс.");
        demoNotes.Add($"Вимагає {1_000_000 / rules.StepTimeUs:0} кроків, але maxSteps = {rules.MaxStepsPerFrame}.");
        demoNotes.Add("Результат: пауза, повідомлення, залишок накопичувача відкинуто.");
        glView.Invalidate();
    }

    /// <summary>Розворот швидкості: команда журналу на поточному кроці, застосовується негайно.</summary>
    private void AddReversal()
    {
        long tick = engine.State.Tick;
        int order = journal.Entries.Count(e => e.Tick == tick) + 1;
        var entry = new JournalEntry { Tick = tick, Order = order, Command = JournalCommands.SetVelocity, Value = -2 };
        try
        {
            journal.Add(entry);
            journal.ApplyPending(engine.State); // застосувати одразу: це команда поточного кроку
            engine.Message = $"Журнал: додано {entry.Describe()} (застосовано перед переходом {tick}→{tick + 1}).";
            RefreshJournalList();
            glView.Invalidate();
        }
        catch (JournalValidationException error)
        {
            MessageBox.Show(this, error.Message, "Журнал команд", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ResetAllSilently()
    {
        engine.Reset();
        sceneRenderer.GhostX = null;
        demoNotes.Clear();
        RefreshJournalList();
    }

    // ----- збереження/завантаження -----------------------------------------

    private void SaveScene()
    {
        using var dialog = new SaveFileDialog
        {
            Filter = "Сцена діагностики (JSON)|*.json",
            FileName = "work1_1_scene.json",
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            SceneFile.Save(dialog.FileName, rules, frameIntervalUs, journal);
            engine.Message = $"Збережено: {Path.GetFileName(dialog.FileName)} (параметри + журнал).";
            glView.Invalidate();
        }
        catch (Exception error)
        {
            MessageBox.Show(this, $"Не вдалося зберегти: {error.Message}", "Збереження", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void LoadScene()
    {
        using var dialog = new OpenFileDialog { Filter = "Сцена діагностики (JSON)|*.json" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        TryLoadSceneFrom(dialog.FileName);
    }

    /// <summary>Завантажити файл сцени: повна перевірка до будь-якої зміни,
    /// у разі помилки — зрозуміле повідомлення без часткового запуску.</summary>
    private void TryLoadSceneFrom(string path)
    {
        try
        {
            var data = SceneFile.Load(path); // повна перевірка до будь-якої зміни
            rules.InitialX = data.InitialX;
            rules.InitialVelocity = data.InitialVelocity;
            rules.StepTimeUs = data.StepTimeUs;
            rules.MaxStepsPerFrame = data.MaxStepsPerFrame;
            frameIntervalUs = data.FrameIntervalUs;
            numFrameInterval.Value = Math.Clamp((decimal)data.FrameIntervalUs, numFrameInterval.Minimum, numFrameInterval.Maximum);
            numMaxSteps.Value = Math.Clamp(data.MaxStepsPerFrame, numMaxSteps.Minimum, numMaxSteps.Maximum);
            journal.Clear();
            foreach (var entry in data.Journal)
                journal.Add(new JournalEntry { Tick = entry.Tick, Order = entry.Order, Command = entry.Command, Value = entry.Value });
            // Після завантаження — початковий стан, а не довільний момент попереднього сеансу.
            mode = RunMode.Paused;
            engine.ReplaceRules(rules, journal);
            sceneRenderer.GhostX = null;
            demoNotes.Clear();
            RefreshJournalList();
            glView.Invalidate();
        }
        catch (SceneFileException error)
        {
            MessageBox.Show(this, error.Message + Environment.NewLine +
                "Сцену не змінено: частковий запуск неможливий.",
                "Завантаження сцени", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    // ----- автоматичні демонстрації (аргумент --demo) ----------------------

    /// <summary>Демо 5: збереження параметрів і журналу та повторне завантаження.</summary>
    private void DemoReload()
    {
        string saved = Path.Combine(AppContext.BaseDirectory, "work1_1_scene.json");
        SceneFile.Save(saved, rules, frameIntervalUs, journal);
        engine.Message = $"Збережено {Path.GetFileName(saved)}: параметри й журнал; сцена відкривається повторно.";
        TryLoadSceneFrom(saved);
        RunToTick(25);
        demoNotes.Add("Демо 5: параметри й журнал збережено та завантажено повторно.");
        demoNotes.Add($"Після завантаження — початковий стан (tick=0), рух до tick=25 відтворює x = {TextOut.Fixed(engine.State.X)} м.");
    }

    /// <summary>Демо помилки: некоректний крок часу у файлі — повідомлення без часткового запуску.</summary>
    private void DemoBadFile()
    {
        string bad = Path.Combine(AppContext.BaseDirectory, "bad_scene.json");
        File.WriteAllText(bad,
            "{\"InitialX\":0,\"InitialVelocity\":2,\"StepTimeUs\":-5,\"MaxStepsPerFrame\":4," +
            "\"FrameIntervalUs\":10000,\"Journal\":[]}");
        TryLoadSceneFrom(bad);
    }

    private void ApplyDemoArgument(string? demo)
    {
        switch (demo)
        {
            case "1":
                DemoTransition();
                break;
            case "2":
                DemoAccumulator();
                break;
            case "3":
                RunToTick(25);
                break;
            case "3cam":
                RunToTick(25);
                cameraAzimuth += 30; // зміна камери під час паузи: підпис не змінюється
                cameraDistance += 1.5;
                engine.Message = "Пауза на tick=25: камеру змінено, підписана світова позиція x = 1.000 м стала.";
                break;
            case "3s":
                RunToTick(25);
                SingleStep();
                break;
            case "4a":
                RunToTick(50);
                break;
            case "4b":
                RunToTick(75);
                break;
            case "4c":
                RunToTick(100);
                break;
            case "overrun":
                DemoOverrun();
                break;
            case "5":
                DemoReload();
                break;
            case "err":
                DemoBadFile();
                break;
        }
        if (demo is not null)
        {
            Text += $"  [{demo}]";
            TopMost = true; // контрольні знімки: вікно поверх інших, щоб кадр містив лише сцену
        }
    }

    // ----- допоміжні елементи інтерфейсу -----------------------------------

    private static Label Section(string text) => new()
    {
        Text = text,
        Width = 370,
        Height = 26,
        Font = new Font("Segoe UI", 10f, FontStyle.Bold),
        ForeColor = Color.FromArgb(40, 60, 110),
    };

    private static Label Note(string text) => new()
    {
        Text = text,
        Width = 370,
        Height = 34,
        Font = new Font("Segoe UI", 8.25f),
        ForeColor = Color.DimGray,
    };

    private static Button Button(string text, Action<object?> onClick)
    {
        var button = new Button
        {
            Text = text,
            Width = 370,
            Height = 30,
        };
        button.Click += (sender, e) => onClick(sender);
        return button;
    }

    private static NumericUpDown Number(decimal value, decimal min, decimal max, decimal increment)
    {
        var number = new NumericUpDown
        {
            Minimum = min,
            Maximum = max,
            Increment = increment,
            Width = 90,
            Font = new Font("Consolas", 9f),
        };
        number.Value = value;
        return number;
    }

    private static FlowLayoutPanel Row(params object[] items)
    {
        var row = new FlowLayoutPanel { Width = 375, Height = 38, WrapContents = false };
        foreach (var item in items)
        {
            switch (item)
            {
                case string text:
                    row.Controls.Add(new Label
                    {
                        Text = text,
                        Width = 120,
                        Height = 28,
                        TextAlign = ContentAlignment.MiddleRight,
                    });
                    break;
                case Button b:
                    b.Width = 100;
                    b.Height = 28;
                    row.Controls.Add(b);
                    break;
                case Control control:
                    row.Controls.Add(control);
                    break;
            }
        }
        return row;
    }

    private void RefreshJournalList()
    {
        journalList.BeginUpdate();
        journalList.Items.Clear();
        foreach (var entry in journal.Entries) journalList.Items.Add(entry.Describe());
        if (journal.Entries.Count == 0) journalList.Items.Add("(журнал порожній)");
        journalList.EndUpdate();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Space: ToggleRunPause(); return true;
            case Keys.Enter: SingleStep(); return true;
            case Keys.Escape: ResetAll(); return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
