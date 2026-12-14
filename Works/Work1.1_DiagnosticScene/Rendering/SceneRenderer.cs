using DiagnosticScene.SceneModel;
using static OpenGL.GL;

namespace DiagnosticScene.Rendering;

/// <summary>
/// Відображення світу: лінійка по X, нерухомий орієнтир, рухомий маркер,
/// «привид» попередньої позиції та підписи контрольних точок. Усі об'єкти
/// читають WorldState і нічого в ньому не змінюють: скільки разів не
/// викликай Draw — координата маркера не зміниться.
/// </summary>
public sealed class SceneRenderer
{
    /// <summary>Позиція «до переходу» для підпису приросту (заповнює демонстрація).</summary>
    public double? GhostX { get; set; }

    /// <summary>Контрольна лінія траси: рух уздовж осі X у площині y=0, z=0.</summary>
    public const double TrackZ = 0;

    public void Draw(WorldState state, int viewportWidth, int viewportHeight)
    {
        if (viewportWidth <= 0 || viewportHeight <= 0) return;

        glClearColor(0.08f, 0.09f, 0.12f, 1);
        glClear(GL_COLOR_BUFFER_BIT | GL_DEPTH_BUFFER_BIT);
        glEnable(GL_DEPTH_TEST);
        glDepthFunc(GL_LEQUAL);
        glEnable(GL_LINE_SMOOTH);

        DrawRuler();
        DrawLandmark();
        DrawGhost();
        DrawMarker(state);
    }

    // ----- нерухомі елементи сцени --------------------------------------

    /// <summary>Лінійка вздовж X: поділки 0.5 м, підписи метрів, траса руху.</summary>
    private static void DrawRuler()
    {
        glLineWidth(1);
        glColor3d(0.35, 0.38, 0.45);
        glBegin(GL_LINES);
        for (int i = -1; i <= 11; i += 1)
        {
            // поперечні штрихи лінійки
            glVertex3d(i - 0.5, 0, TrackZ - 0.3);
            glVertex3d(i - 0.5, 0, TrackZ + 0.3);
        }
        glEnd();

        glColor3d(0.55, 0.58, 0.65);
        glBegin(GL_LINES);
        glVertex3d(-0.5, 0, TrackZ);
        glVertex3d(10.5, 0, TrackZ);   // траса руху маркера
        glVertex3d(-0.5, 0, TrackZ - 0.3);
        glVertex3d(-0.5, 0, TrackZ + 0.3);
        glEnd();

        // підписи міток лінійки (0 м, 1 м, …)
        for (int i = 0; i <= 10; i++)
        {
            glColor3d(0.25, 0.27, 0.33);
            glBegin(GL_LINES);
            glVertex3d(i, 0, TrackZ - 0.12);
            glVertex3d(i, 0, TrackZ + 0.12);
            glEnd();
            TextOut.DrawWorld($"{i} м", i - 0.12, 0.02, TrackZ - 0.55, 0.62, 0.65, 0.72);
        }
    }

    /// <summary>Нерухомий орієнтир — конус у точці x=0 позаду траси.</summary>
    private static void DrawLandmark()
    {
        const double baseZ = TrackZ - 1.2;
        glLineWidth(2);
        glColor3d(0.25, 0.75, 0.45);
        glBegin(GL_TRIANGLES);
        glVertex3d(0, 1.0, baseZ);
        glVertex3d(-0.35, 0, baseZ - 0.3);
        glVertex3d(0.35, 0, baseZ - 0.3);

        glVertex3d(0, 1.0, baseZ);
        glVertex3d(0.35, 0, baseZ - 0.3);
        glVertex3d(0.35, 0, baseZ + 0.3);

        glVertex3d(0, 1.0, baseZ);
        glVertex3d(0.35, 0, baseZ + 0.3);
        glVertex3d(-0.35, 0, baseZ + 0.3);

        glVertex3d(0, 1.0, baseZ);
        glVertex3d(-0.35, 0, baseZ + 0.3);
        glVertex3d(-0.35, 0, baseZ - 0.3);
        glEnd();

        // вертикальна проекція орієнтира на трасу: точка x=0
        glEnable(GL_BLEND);
        glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
        glColor4d(0.25, 0.75, 0.45, 0.35);
        glBegin(GL_LINES);
        glVertex3d(0, 0, baseZ);
        glVertex3d(0, 0, TrackZ);
        glEnd();
        glDisable(GL_BLEND);

        TextOut.DrawWorld("орієнтир (x = 0)", -0.9, 1.12, baseZ, 0.35, 0.9, 0.5);
    }

    /// <summary>«Привид» — підписана позиція ДО останнього переходу.</summary>
    private void DrawGhost()
    {
        if (GhostX is not { } ghostX) return;
        DrawCube(ghostX, 0.8, 0.8, 0.8, alpha: 0.45);
        TextOut.DrawWorld($"до: {TextOut.Fixed(ghostX)} м", ghostX - 0.7, 0.38, TrackZ, 0.75, 0.75, 0.75);
    }

    /// <summary>Рухомий маркер — підписаний куб у точці (state.X; 0; 0).</summary>
    private static void DrawMarker(WorldState state)
    {
        DrawCube(state.X, 0.9, 0.35, 0.35, alpha: 1);
        TextOut.DrawWorld($"x = {TextOut.Fixed(state.X)} м",
            state.X - 0.35, 0.75, TrackZ, 1, 0.55, 0.4);
    }

    private static void DrawCube(double x, double r, double g, double b, double alpha)
    {
        const double s = 0.16; // піврозмір
        double z = TrackZ;
        if (alpha < 1)
        {
            glEnable(GL_BLEND);
            glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
            glDepthMask(0);
        }
        glColor4d(r, g, b, alpha);
        glBegin(GL_QUADS);
        // нижня і верхня грані
        glVertex3d(x - s, 0, z - s); glVertex3d(x + s, 0, z - s);
        glVertex3d(x + s, 0, z + s); glVertex3d(x - s, 0, z + s);
        glVertex3d(x - s, 2 * s, z - s); glVertex3d(x + s, 2 * s, z - s);
        glVertex3d(x + s, 2 * s, z + s); glVertex3d(x - s, 2 * s, z + s);
        // бічні грані
        glVertex3d(x - s, 0, z - s); glVertex3d(x + s, 0, z - s);
        glVertex3d(x + s, 2 * s, z - s); glVertex3d(x - s, 2 * s, z - s);

        glVertex3d(x - s, 0, z + s); glVertex3d(x + s, 0, z + s);
        glVertex3d(x + s, 2 * s, z + s); glVertex3d(x - s, 2 * s, z + s);

        glVertex3d(x - s, 0, z - s); glVertex3d(x - s, 0, z + s);
        glVertex3d(x - s, 2 * s, z + s); glVertex3d(x - s, 2 * s, z - s);

        glVertex3d(x + s, 0, z - s); glVertex3d(x + s, 0, z + s);
        glVertex3d(x + s, 2 * s, z + s); glVertex3d(x + s, 2 * s, z - s);
        glEnd();
        if (alpha < 1)
        {
            glDepthMask(1);
            glDisable(GL_BLEND);
        }
    }
}
