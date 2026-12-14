using Work42.Rendering;
using Work42.SceneModel;
using Work42.Terrain;
using static OpenGL.WGL;

namespace Work42.UI;

/// <summary>Головне вікно ПР 4.2: 3D-вигляд, параметри, карта висот, профіль, дослідження.</summary>
public sealed class MainForm : Form
{
    private readonly SplitContainer split = new();
    private readonly OpenGL.glView view = new();
    private readonly TerrainView terrain = new();
    private readonly PropertyGrid grid = new();
    private readonly HeightmapPanel mapPanel = new();
    private readonly ProfilePanel profilePanel = new();
    private readonly FlowLayoutPanel buttons = new();
    private readonly Label status = new();
    private readonly Label errorBanner = new();
    private readonly TextBox reportBox = new();
    private readonly Button buttonGenerate, buttonManual, buttonDefault, buttonBmp, buttonMasks, buttonRepeat, buttonStudy, buttonBadSize, buttonTop, buttonAuto;
    private readonly CheckBox checkWire, checkGuides;

    private TerrainParameters parameters = new();
    private DiamondSquareResult? result;
    private double[]? previousMap;
    private string exportDirectory = "Exports";

    public MainForm()
    {
        Text = "ПР 4.2 — Ландшафт методом Diamond-Square";
        ClientSize = new Size(1560, 900);
        StartPosition = FormStartPosition.CenterScreen;

        view.Dock = DockStyle.Fill;
        view.Font = new Font("Consolas", 10);
        view.Paint += ViewPaint;
        view.Resize += (_, _) => view.Invalidate();
        view.RenderContextCreated += ViewContextCreated;
        view.RenderContextReleasing += ViewContextReleasing;

        var orbitDrag = new Point();
        bool dragging = false;
        view.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) { dragging = true; orbitDrag = e.Location; view.Focus(); } };
        view.MouseMove += (_, e) => { if (dragging) { terrain.Camera.Orbit(e.X - orbitDrag.X, e.Y - orbitDrag.Y); orbitDrag = e.Location; view.Invalidate(); } };
        view.MouseUp += (_, _) => dragging = false;
        view.MouseWheel += (_, e) => { terrain.Camera.Zoom(e.Delta); view.Invalidate(); };
        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.R) { terrain.FitCamera(); view.Invalidate(); }
            if (e.KeyCode == Keys.T) { terrain.Camera.TopView(terrain.Camera.MaxDistance * 0.75); view.Invalidate(); }
        };

        grid.SelectedObject = parameters;
        grid.PropertyValueChanged += (_, _) => view.Invalidate();
        grid.Dock = DockStyle.Top;
        grid.Height = 330;
        grid.Font = new Font("Segoe UI", 9.75f);

        buttonGenerate = MakeButton("Згенерувати за параметрами", GenerateMain);
        buttonDefault = MakeButton("Основний запуск 65×65", GenerateDefault);
        buttonManual = MakeButton("Ручний приклад 5×5 (без випадку)", GenerateManual);
        buttonBmp = MakeButton("Зберегти карту висот BMP", () => SaveBmp());
        buttonMasks = MakeButton("Зберегти маски рівнів", () => SaveLevelMasks());
        buttonRepeat = MakeButton("Перевірка повторюваності", CheckRepeat);
        buttonStudy = MakeButton("Дослідження roughness 0.3/0.5/0.7", RunStudy);
        buttonBadSize = MakeButton("Контроль помилки: розмір 64", DemonstrateSizeError);
        buttonTop = MakeButton("Вид згори (межі)", ShowTopView);
        buttonAuto = MakeButton("Авто-скриншоти контрольних станів", () => RunAutoShots());

        checkWire = MakeCheck("Показувати каркас", value => { terrain.Wireframe = value; view.Invalidate(); });
        checkGuides = MakeCheck("Осі, межі та підписи", value => { terrain.ShowGuides = value; view.Invalidate(); });

        buttons.Dock = DockStyle.Top;
        buttons.Height = 250;
        buttons.FlowDirection = FlowDirection.LeftToRight;
        buttons.WrapContents = true;
        foreach (var control in new Control[] { buttonGenerate, buttonDefault, buttonManual, buttonBmp, buttonMasks, buttonRepeat, buttonStudy, buttonBadSize, buttonTop, buttonAuto, checkWire, checkGuides })
            buttons.Controls.Add(control);

        status.Dock = DockStyle.Bottom;
        status.Height = 46;
        status.Font = new Font("Consolas", 9);
        status.ForeColor = Color.White;
        status.BackColor = Color.FromArgb(24, 26, 32);
        status.TextAlign = ContentAlignment.MiddleLeft;
        status.Text = "Стан: натисніть «Згенерувати».";

        errorBanner.Dock = DockStyle.Bottom;
        errorBanner.Height = 40;
        errorBanner.Font = new Font("Consolas", 9.5f, FontStyle.Bold);
        errorBanner.ForeColor = Color.White;
        errorBanner.BackColor = Color.FromArgb(150, 26, 16);
        errorBanner.TextAlign = ContentAlignment.MiddleLeft;
        errorBanner.Visible = false;

        reportBox.Dock = DockStyle.Bottom;
        reportBox.Height = 118;
        reportBox.ReadOnly = true;
        reportBox.Multiline = true;
        reportBox.ScrollBars = ScrollBars.Vertical;
        reportBox.Font = new Font("Consolas", 9);
        reportBox.BackColor = Color.FromArgb(24, 26, 32);
        reportBox.ForeColor = Color.White;
        reportBox.Text = "Звіт дослідження з'явиться тут.";

        mapPanel.Height = 220;
        mapPanel.Dock = DockStyle.Top;

        profilePanel.Height = 230;
        profilePanel.Dock = DockStyle.Top;

        var right = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(24, 26, 32), AutoScroll = true };
        right.Controls.Add(profilePanel);
        right.Controls.Add(mapPanel);
        right.Controls.Add(buttons);
        right.Controls.Add(grid);

        split.Dock = DockStyle.Fill;
        split.SplitterDistance = 1080;
        split.Panel1.Controls.Add(view);
        split.Panel2.Controls.Add(right);
        split.Panel2.Padding = new Padding(4);

        Controls.Add(split);
        Controls.Add(reportBox);
        Controls.Add(errorBanner);
        Controls.Add(status);
        status.BringToFront();
        errorBanner.BringToFront();

        view.Invalidate();
    }

    private Button MakeButton(string text, Action onClick)
    {
        var button = new Button { Text = text, AutoSize = true, Font = new Font("Segoe UI", 9) };
        button.Click += (_, _) => onClick();
        return button;
    }

    private CheckBox MakeCheck(string text, Action<bool> onChange)
    {
        var checkBox = new CheckBox { Text = text, AutoSize = true, Checked = true, Font = new Font("Segoe UI", 9) };
        checkBox.CheckedChanged += (_, _) => onChange(checkBox.Checked);
        return checkBox;
    }

    private void ViewContextCreated(OpenGL.glView sender, nint context)
    {
        terrain.FontId = CreateBitmapFont(view.Font);
    }

    private void ViewContextReleasing(OpenGL.glView sender, nint context)
    {
        if (terrain.FontId != 0) FreeBitmapFont(terrain.FontId);
        terrain.FontId = 0;
    }

    private void ViewPaint(object? sender, PaintEventArgs e)
    {
        terrain.Draw(view.ClientSize.Width, view.ClientSize.Height, view.Font);
    }

    /// <summary>Основний запуск: карта 65×65 на ділянці 256×256 м, кути нульові, амплітуда 16 м, спад 0.5.</summary>
    private void GenerateDefault()
    {
        parameters = new TerrainParameters();
        grid.SelectedObject = parameters;
        RunGeneration("основний 65×65");
    }

    private void GenerateMain() => RunGeneration($"основний {parameters.MapSize}×{parameters.MapSize}");

    /// <summary>Ручний тест 5×5: без випадкових змін, кути 0;0;0;16.</summary>
    private void GenerateManual()
    {
        parameters = new TerrainParameters
        {
            MapSize = 5,
            StartAmplitude = 16,
            AmplitudeDecay = 0.5,
            Seed = parameters.Seed,
            ZeroRandomOffsets = true,
            ManualCornerPattern = true,
        };
        grid.SelectedObject = parameters;
        RunGeneration("ручний 5×5 (зміщення = 0, кути 0;0;0;16)");
        SaveLevelMasks(silent: true);
    }

    private void RunGeneration(string mode)
    {
        try
        {
            var generation = DiamondSquareGenerator.Generate(parameters);
            result = generation;
            previousMap = null;

            int size = generation.Size;
            double spacing = parameters.TileSizeMeters / (size - 1);
            terrain.SetTerrain(generation.Heights, parameters.TileSizeMeters,
                parameters.ManualCornerPattern && size == 5,
                $"ПР 4.2 Diamond-Square, режим: {mode}",
                $"карта {size}×{size} · ділянка {parameters.TileSizeMeters:0}×{parameters.TileSizeMeters:0} м · крок сітки {spacing:0.##} м · seed {parameters.Seed}",
                $"амплітуда {parameters.StartAmplitude:0.#} м · спад {parameters.AmplitudeDecay:0.##} · рівнів {generation.LevelCount} · час {generation.GenerationMilliseconds:0.###} мс",
                $"висоти {generation.MinHeight:0.##} .. {generation.MaxHeight:0.##} м · перезаписів комірок {generation.Overwrites} (мусить бути 0)");

            mapPanel.UpdateMap(generation.Heights, parameters.TileSizeMeters);
            profilePanel.UpdateProfiles(generation.Heights, parameters.TileSizeMeters);
            previousMap = Flatten(generation.Heights);
            status.Text = $"Згенеровано: {size}×{size}, {generation.LevelCount} рівнів, {generation.GenerationMilliseconds:0.###} мс.";
            errorBanner.Visible = false;
            view.Invalidate();
        }
        catch (Exception error) when (error is InvalidOperationException or OverflowException)
        {
            // Повідомлення без модальних вікон: банер і статус не блокують інтерфейс.
            errorBanner.Text = " ВІДМОВА: " + error.Message;
            errorBanner.Visible = true;
            status.Text = "Некоректні параметри — поверхню не змінено (попередня карта збережена).";
        }
    }

    /// <summary>Контрольний сценарій: неприпустимий розмір має відхилятися з повідомленням.</summary>
    private void DemonstrateSizeError()
    {
        parameters = new TerrainParameters { MapSize = 64 };
        grid.SelectedObject = parameters;
        RunGeneration("спроба 64×64 (очікується відмова)");
    }

    private void ShowTopView()
    {
        terrain.Camera.TopView(terrain.Camera.Distance);
        view.Invalidate();
    }

    private void CheckRepeat()
    {
        if (result == null || previousMap == null)
        {
            status.Text = "Повторюваність: спочатку згенеруйте ландшафт.";
            return;
        }
        var again = DiamondSquareGenerator.Generate(parameters);
        var current = Flatten(again.Heights);
        int matches = 0;
        for (int i = 0; i < current.Length; i++)
            if (current[i] == previousMap[i]) matches++;
        double percent = 100.0 * matches / current.Length;
        terrain.SetRepeatLine($"повторний запуск із seed {parameters.Seed}: збіг {matches}/{current.Length} ({percent:0.#}%)");
        view.Invalidate();
        status.Text = $"Повторюваність: {matches}/{current.Length} ({percent:0.#}%). Див. рядок HUD у 3D-вигляді.";
    }

    private void SaveBmp()
    {
        if (result == null) { status.Text = "Експорт: спочатку згенеруйте ландшафт."; return; }
        Directory.CreateDirectory(exportDirectory);
        string path = Path.Combine(exportDirectory, $"heightmap_{result.Size}x{result.Size}.bmp");
        HeightmapBmpWriter.Write(path, result.Heights);
        status.Text = $"Карта висот збережена: {Path.GetFullPath(path)}";
    }

    private void SaveLevelMasks(bool silent = false)
    {
        if (result == null)
        {
            status.Text = "Маски рівнів: спочатку згенеруйте ландшафт.";
            return;
        }
        Directory.CreateDirectory(Path.Combine(exportDirectory, "level_masks"));
        for (int level = 0; level < result.LevelMasks.Count; level++)
        {
            string path = Path.Combine(exportDirectory, "level_masks", $"mask_level_{level + 1}.bmp");
            WriteMask(path, result.LevelMasks[level]);
        }
        status.Text = $"Маски рівнів збережені: {Path.GetFullPath(Path.Combine(exportDirectory, "level_masks"))}";
        if (!silent) return;
    }

    /// <summary>Зображення визначених позицій після рівня: біле — визначено, чорне — ще ні.</summary>
    private static void WriteMask(string path, bool[,] mask)
    {
        using var bitmap = new Bitmap(mask.GetLength(0), mask.GetLength(1));
        for (int x = 0; x < mask.GetLength(0); x++)
            for (int z = 0; z < mask.GetLength(1); z++)
            {
                byte value = mask[x, z] ? (byte)255 : (byte)0;
                bitmap.SetPixel(x, z, Color.FromArgb(value, value, value));
            }
        bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Bmp);
    }

    /// <summary>Дослідження параметра: три коефіцієнти спаду амплітуди за сталої території та seed.</summary>
    private void RunStudy()
    {
        var lines = new List<string>
        {
            "Дослідження Diamond-Square: коефіцієнт спаду амплітуди (roughness).",
            $"Карта {parameters.MapSize}×{parameters.MapSize}, ділянка {parameters.TileSizeMeters:0}×{parameters.TileSizeMeters:0} м, seed {parameters.Seed}, амплітуда {parameters.StartAmplitude:0.#} м.",
        };
        foreach (double decay in new[] { 0.3, 0.5, 0.7 })
        {
            var variant = parameters.Clone();
            variant.AmplitudeDecay = decay;
            var study = DiamondSquareGenerator.Generate(variant);
            var stats = MapStatistics.Compute(study.Heights, parameters.TileSizeMeters);
            lines.Add($"спад {decay:0.0}: висоти {study.MinHeight,8:0.##} … {study.MaxHeight,8:0.##} м | " +
                $"сер. |градієнт| центр {stats.InteriorGradient:0.000}, край {stats.BoundaryGradient:0.000} м/м | " +
                $"{study.GenerationMilliseconds,6:0.###} мс | рівнів {study.LevelCount}");
        }
        lines.Add("Висновок: менший спад швидко гасить рельєф (гладка рівнина біля нульових кутів),");
        lines.Add("більший — зберігає амплітуду на всіх рівнях, тому поверхня грубіша, а крайові");
        lines.Add("артефакти (усереднення трьох сусідів на межі) помітніші.");

        Directory.CreateDirectory(exportDirectory);
        string path = Path.Combine(exportDirectory, "study_roughness.txt");
        File.WriteAllLines(path, lines);
        reportBox.Lines = lines.ToArray();
        status.Text = "Звіт дослідження: " + Path.GetFullPath(path);
    }

    /// <summary>Автоматичний обхід контрольних станів із власними скриншотами вікна.</summary>
    private bool autoRunning;

    private async void RunAutoShots()
    {
        if (autoRunning) return;
        autoRunning = true;
        var shots = Path.Combine(exportDirectory, "shots");
        Directory.CreateDirectory(shots);
        try
        {
            await Step(() => { GenerateManual(); terrain.Camera.Reset(parameters.TileSizeMeters * 1.25); }, 1200);
            CaptureShot(Path.Combine(shots, "shot_1_manual_5x5.png"));
            await Step(() => { GenerateDefault(); terrain.Camera.Reset(parameters.TileSizeMeters * 1.7); }, 1200);
            CaptureShot(Path.Combine(shots, "shot_2_surface_65.png"));
            await Step(ShowTopView, 900);
            CaptureShot(Path.Combine(shots, "shot_3_top_view.png"));
            await Step(() => { GenerateDefault(); terrain.Camera.Reset(parameters.TileSizeMeters * 1.7); CheckRepeat(); }, 1200);
            CaptureShot(Path.Combine(shots, "shot_4_repeat.png"));
            await Step(DemonstrateSizeError, 900);
            CaptureShot(Path.Combine(shots, "shot_5_size_error.png"));
            await Step(() => { GenerateDefault(); terrain.Camera.Reset(parameters.TileSizeMeters * 1.7); RunStudy(); }, 1400);
            CaptureShot(Path.Combine(shots, "shot_6_study.png"));
            await Step(() => SaveBmp(), 600);
            status.Text = $"Готово: контрольні скриншоти у {Path.GetFullPath(shots)}";
        }
        catch (Exception error)
        {
            MessageBox.Show(this, error.Message, "Авто-скриншоти", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            autoRunning = false;
        }
    }

    private async static Task Step(Action action, int pauseMilliseconds)
    {
        action();
        await Task.Delay(pauseMilliseconds);
    }

    /// <summary>Знімок власного вікна без зовнішніх інструментів.</summary>
    private void CaptureShot(string path)
    {
        Activate();
        TopMost = true;
        Application.DoEvents();
        var bounds = Bounds;
        using var bitmap = new Bitmap(bounds.Width, bounds.Height);
        using (var graphics = Graphics.FromImage(bitmap))
            graphics.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bitmap.Size);
        bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        TopMost = false;
        status.Text = "Скриншот: " + Path.GetFullPath(path);
    }

    private static double[] Flatten(double[,] map)
    {
        int size = map.GetLength(0);
        var flat = new double[size * size];
        for (int x = 0; x < size; x++)
            for (int z = 0; z < size; z++)
                flat[x * size + z] = map[x, z];
        return flat;
    }
}
