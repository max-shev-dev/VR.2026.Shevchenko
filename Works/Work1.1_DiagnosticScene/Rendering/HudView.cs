using DiagnosticScene.SceneModel;
using static OpenGL.GL;

namespace DiagnosticScene.Rendering;

/// <summary>
/// HUD діагностичної сцени: tick, модельний час, позиція і швидкість
/// маркера, залишок накопичувача (lagUs) та режим виконання. Разом
/// з HUD виводяться підписи демонстрацій — «в сцені», а не на зовнішніх
/// кнопках, щоб контрольні стани були підписані на самому зображенні.
/// </summary>
public sealed class HudView
{
    public IReadOnlyList<string> Notes { get; set; } = [];

    public void Draw(WorldState state, SimulationRules rules, RunMode mode,
        string? message, int width, int height, Font font)
    {
        if (width < 40 || height < 60) return;


        string modeText = mode switch
        {
            RunMode.Running => "РУХ",
            RunMode.Paused => "ПАУЗА",
            _ => "?",
        };

        var lines = new List<string>
        {
            $"tick = {state.Tick}    t = {TextOut.Fixed(state.ModelTime, 3)} с    режим: {modeText}",
            $"x = {TextOut.Fixed(state.X)} м    v = {TextOut.Signed(state.Velocity)} м/с",
            $"накопичувач (lagUs) = {state.AccumulatorUs:0} мкс    h = {TextOut.Fixed(rules.StepTimeUs / 1000.0, 1)} мс ({rules.StepTimeUs:0} мкс)    maxSteps/кадр = {rules.MaxStepsPerFrame}",
        };
        if (message is not null) lines.Add(message);
        lines.AddRange(Notes);

        int spacing = font.Height + 4;
        int panelWidth = Math.Min(width - 8, lines.Max(line => Measure(line, font)) + 20);
        int panelHeight = lines.Count * spacing + 10;

        glPushAttrib(GL_ENABLE_BIT | GL_DEPTH_BUFFER_BIT | GL_CURRENT_BIT | GL_COLOR_BUFFER_BIT | GL_TRANSFORM_BIT);
        glMatrixMode(GL_PROJECTION); glPushMatrix();
        glMatrixMode(GL_MODELVIEW); glPushMatrix();
        try
        {
            glMatrixMode(GL_PROJECTION); glLoadIdentity();
            glOrtho(0, width, 0, height, -1, 1);
            glMatrixMode(GL_MODELVIEW); glLoadIdentity();
            glDisable(GL_DEPTH_TEST); glDepthMask(0);
            glDisable(GL_LIGHTING); glDisable(GL_TEXTURE_2D); glDisable(GL_CULL_FACE);
            glEnable(GL_BLEND); glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);

            glColor4d(0, 0, 0, 0.72);
            glBegin(GL_QUADS);
            glVertex2d(4, height - 4);
            glVertex2d(4 + panelWidth, height - 4);
            glVertex2d(4 + panelWidth, height - 4 - panelHeight);
            glVertex2d(4, height - 4 - panelHeight);
            glEnd();
            glDisable(GL_BLEND);

            for (int i = 0; i < lines.Count; i++)
            {
                bool isNote = i >= lines.Count - Notes.Count - (message is null ? 0 : 1) && i >= 3;
                double color = isNote ? 0.95 : 1.0;
                TextOut.DrawScreen(lines[i], 10, height - 12 - font.Height - i * spacing, color, color, color);
            }
        }
        finally
        {
            glMatrixMode(GL_MODELVIEW); glPopMatrix();
            glMatrixMode(GL_PROJECTION); glPopMatrix();
            glPopAttrib();
        }
    }

    private static int Measure(string text, Font font) =>
        System.Windows.Forms.TextRenderer.MeasureText(text, font,
            System.Drawing.Size.Empty,
            System.Windows.Forms.TextFormatFlags.NoPadding |
            System.Windows.Forms.TextFormatFlags.SingleLine |
            System.Windows.Forms.TextFormatFlags.NoPrefix).Width;
}
