using static OpenGL.GLU;
using static OpenGL.GL;
using static OpenGL.WGL;

namespace Work42.Rendering;

/// <summary>Підписана точка у просторі сцени.</summary>
public sealed record SceneLabel(double X, double Y, double Z, string Text);

/// <summary>Побудова зображення ландшафту в контексті OpenGL: поверхня, каркас,
/// межі, осі з масштабом, підписані контрольні точки та HUD.</summary>
public sealed class TerrainView
{
    private double[,] heights = new double[1, 1];
    private double tileSize = 256;
    private readonly List<SceneLabel> labels = new();
    private bool wireframe;
    private bool showGuides = true;
    private uint fontId;
    private string modeLine = "режим: не згенеровано";
    private string statsLine = "";
    private string diagnosticLine = "";
    private string repeatLine = "";

    public OrbitCamera Camera { get; } = new();

    /// <summary>Ідентифікатор растрового шрифту, створеного разом із контекстом OpenGL.</summary>
    public uint FontId
    {
        get => fontId;
        set => fontId = value;
    }

    public bool Wireframe
    {
        get => wireframe;
        set { wireframe = value; }
    }

    public bool ShowGuides
    {
        get => showGuides;
        set { showGuides = value; }
    }

    /// <summary>Оновити дані поверхні та підписи контрольних точок.</summary>
    public void SetTerrain(double[,] newHeights, double newTileSize, bool manualExample,
        string mode, string stats, string diagnostics, string repeatInfo)
    {
        heights = newHeights;
        tileSize = newTileSize;
        modeLine = mode;
        statsLine = stats;
        diagnosticLine = diagnostics;
        repeatLine = repeatInfo;
        labels.Clear();

        int size = heights.GetLength(0), last = size - 1;
        double spacing = tileSize / last;
        double W(int index) => index * spacing - tileSize * 0.5;

        double min = double.PositiveInfinity, max = double.NegativeInfinity;
        int maxX = 0, maxZ = 0;
        for (int x = 0; x < size; x++)
            for (int z = 0; z < size; z++)
            {
                double h = heights[x, z];
                if (h < min) min = h;
                if (h > max) { max = h; maxX = x; maxZ = z; }
            }

        if (manualExample)
        {
            // Ручний приклад 5×5: підписи кутів, центра і середини крайніх ребер.
            labels.Add(new SceneLabel(W(0), heights[0, 0], W(0), $"кут (0;0) h={Fmt(heights[0, 0])}"));
            labels.Add(new SceneLabel(W(last), heights[last, 0], W(0), $"кут ({last};0) h={Fmt(heights[last, 0])}"));
            labels.Add(new SceneLabel(W(0), heights[0, last], W(last), $"кут (0;{last}) h={Fmt(heights[0, last])}"));
            labels.Add(new SceneLabel(W(last), heights[last, last], W(last), $"кут ({last};{last}) h={Fmt(heights[last, last])}"));
            int c = last / 2;
            labels.Add(new SceneLabel(W(c), heights[c, c], W(c), $"центр ({c};{c}) h={Fmt(heights[c, c])}"));
            labels.Add(new SceneLabel(W(c), heights[c, 0], W(0), $"середина ребра ({c};0) h={Frac(heights[c, 0])}"));
            labels.Add(new SceneLabel(W(c), heights[c, last], W(last), $"середина ребра ({c};{last}) h={Frac(heights[c, last])}"));
            labels.Add(new SceneLabel(W(0), heights[0, c], W(c), $"середина ребра (0;{c}) h={Frac(heights[0, c])}"));
            labels.Add(new SceneLabel(W(last), heights[last, c], W(c), $"середина ребра ({last};{c}) h={Frac(heights[last, c])}"));
        }
        else
        {
            labels.Add(new SceneLabel(W(0), heights[0, 0], W(0), $"кут (0;0) h={Fmt(heights[0, 0])} м"));
            labels.Add(new SceneLabel(W(last), heights[last, last], W(last), $"кут ({last};{last}) h={Fmt(heights[last, last])} м"));
            labels.Add(new SceneLabel(W(maxX), max, W(maxZ), $"максимум h={Fmt(max)} м у ({maxX};{maxZ})"));
        }

        Camera.Target = (0, (min + max) * 0.5, 0);
        Camera.MinDistance = tileSize * 0.05;
        Camera.MaxDistance = tileSize * 6;
        Camera.Distance = manualExample ? tileSize * 1.25 : tileSize * 1.7;
    }

    private static string Fmt(double value) => value.ToString("0.##");
    private static string Frac(double value) =>
        Math.Abs(value - 4.0 / 3.0) < 1e-9 ? "4/3" : Math.Abs(value - 20.0 / 3.0) < 1e-9 ? "20/3" : value.ToString("0.###");

    /// <summary>Оновити рядок HUD про повторюваність.</summary>
    public void SetRepeatLine(string line)
    {
        repeatLine = line;
    }

    /// <summary>Масштабувати камеру під щойно згенеровану ділянку.</summary>
    public void FitCamera() => Camera.Distance = tileSize * 1.7;

    /// <summary>Повне зображення кадру у поточному контексті.</summary>
    public void Draw(int width, int height, Font font)
    {
        if (width <= 0 || height <= 0) return;
        glClearColor(0.07f, 0.09f, 0.13f, 1f);
        glClear(GL_COLOR_BUFFER_BIT | GL_DEPTH_BUFFER_BIT);
        glEnable(GL_DEPTH_TEST);
        glDisable(GL_LIGHTING);
        glDisable(GL_TEXTURE_2D);

        glViewport(0, 0, width, height);
        glMatrixMode(GL_PROJECTION);
        glLoadIdentity();
        double aspect = (double)width / height;
        gluPerspective(Camera.FovDegrees, aspect, tileSize * 0.005, tileSize * 12);
        glMatrixMode(GL_MODELVIEW);
        glLoadIdentity();
        var (px, py, pz) = Camera.Position;
        var (tx, ty, tz) = Camera.Target;
        gluLookAt(px, py, pz, tx, ty, tz, 0, 1, 0);

        DrawSurface();
        if (Wireframe) DrawWireframe();
        if (ShowGuides)
        {
            DrawBoundary();
            DrawAxes();
            DrawMarkers();
        }

        // Накладка: підписи точок та HUD у екранних координатах.
        glMatrixMode(GL_PROJECTION); glPushMatrix(); glLoadIdentity();
        glOrtho(0, width, 0, height, -1, 1);
        glMatrixMode(GL_MODELVIEW); glPushMatrix(); glLoadIdentity();
        glDisable(GL_DEPTH_TEST);
        if (ShowGuides) DrawLabels(width, height, font);
        DrawHud(width, height, font);
        glMatrixMode(GL_PROJECTION); glPopMatrix();
        glMatrixMode(GL_MODELVIEW); glPopMatrix();
        glEnable(GL_DEPTH_TEST);
    }

    private void DrawSurface()
    {
        int size = heights.GetLength(0), last = size - 1;
        double spacing = tileSize / last;
        double half = tileSize * 0.5;
        double min = double.PositiveInfinity, max = double.NegativeInfinity;
        foreach (double h in heights) { min = Math.Min(min, h); max = Math.Max(max, h); }
        double range = max > min ? max - min : 1;

        glPolygonMode(GL_FRONT_AND_BACK, GL_FILL);
        glBegin(GL_TRIANGLES);
        for (int z = 0; z < last; z++)
            for (int x = 0; x < last; x++)
            {
                EmitVertex(x, z, min, range, spacing, half);
                EmitVertex(x, z + 1, min, range, spacing, half);
                EmitVertex(x + 1, z, min, range, spacing, half);

                EmitVertex(x + 1, z, min, range, spacing, half);
                EmitVertex(x, z + 1, min, range, spacing, half);
                EmitVertex(x + 1, z + 1, min, range, spacing, half);
            }
        glEnd();
    }

    private void EmitVertex(int x, int z, double min, double range, double spacing, double half)
    {
        double h = heights[x, z];
        double worldX = x * spacing - half, worldZ = z * spacing - half;
        // Ламбертівська освітленість за центральними різницями висот.
        int size = heights.GetLength(0), lastIdx = size - 1;
        int left = Math.Max(0, x - 1), right = Math.Min(lastIdx, x + 1);
        int back = Math.Max(0, z - 1), front = Math.Min(lastIdx, z + 1);
        double nx = -(heights[right, z] - heights[left, z]) / ((right - left) * spacing);
        double nz = -(heights[x, front] - heights[x, back]) / ((front - back) * spacing);
        double length = Math.Sqrt(nx * nx + 1 + nz * nz);
        double light = Math.Max(0, (nx * -0.45 + 0.85 + nz * -0.28) / length);
        double shade = 0.45 + 0.55 * light;

        double t = (h - min) / range;
        double r, g, b;
        if (t < 0.5)
        {
            double k = t / 0.5;
            r = 0.16 + k * (0.58 - 0.16);
            g = 0.42 + k * (0.50 - 0.42);
            b = 0.15 + k * (0.30 - 0.15);
        }
        else
        {
            double k = (t - 0.5) / 0.5;
            r = 0.58 + k * (0.97 - 0.58);
            g = 0.50 + k * (0.97 - 0.50);
            b = 0.30 + k * (0.97 - 0.30);
        }
        glColor3d(r * shade, g * shade, b * shade);
        glVertex3d(worldX, h, worldZ);
    }

    private void DrawWireframe()
    {
        int size = heights.GetLength(0), last = size - 1;
        double spacing = tileSize / last, half = tileSize * 0.5;
        glPushAttrib(GL_CURRENT_BIT | GL_LINE_BIT);
        try
        {
            glColor3d(0.10, 0.10, 0.12);
            glLineWidth(1);
            glBegin(GL_LINES);
            for (int i = 0; i < size; i++)
            {
                double w = i * spacing - half;
                for (int j = 0; j < last; j++)
                {
                    double a = j * spacing - half, b = (j + 1) * spacing - half;
                    glVertex3d(w, heights[i, j] + 0.02, a); glVertex3d(w, heights[i, j + 1] + 0.02, b);
                    glVertex3d(a, heights[j, i] + 0.02, w); glVertex3d(b, heights[j + 1, i] + 0.02, w);
                }
            }
            glEnd();
        }
        finally { glPopAttrib(); }
    }

    /// <summary>Яскравий контур меж — видно згори, освітлення не приховує крайових дефектів.</summary>
    private void DrawBoundary()
    {
        int size = heights.GetLength(0), last = size - 1;
        double spacing = tileSize / last, half = tileSize * 0.5;
        glPushAttrib(GL_CURRENT_BIT | GL_LINE_BIT);
        try
        {
            glColor3d(0.15, 0.95, 1.0);
            glLineWidth(2);
            glBegin(GL_LINE_LOOP);
            for (int i = 0; i <= last; i++) glVertex3d(i * spacing - half, heights[i, 0] + 0.4, -half);
            for (int i = 0; i <= last; i++) glVertex3d(half, heights[last, i] + 0.4, i * spacing - half);
            for (int i = last; i >= 0; i--) glVertex3d(i * spacing - half, heights[i, last] + 0.4, half);
            for (int i = last; i >= 0; i--) glVertex3d(-half, heights[0, i] + 0.4, i * spacing - half);
            glEnd();
        }
        finally { glPopAttrib(); }
    }

    /// <summary>Осі з підписами та лінійка масштабу 64 м.</summary>
    private void DrawAxes()
    {
        double half = tileSize * 0.5;
        glPushAttrib(GL_CURRENT_BIT | GL_LINE_BIT);
        try
        {
            glLineWidth(2);
            glBegin(GL_LINES);
            glColor3d(0.95, 0.25, 0.25); // X — червона, вздовж південного краю
            glVertex3d(-half, 0, -half - tileSize * 0.04); glVertex3d(half, 0, -half - tileSize * 0.04);
            glColor3d(0.25, 0.95, 0.35); // Z — зелена, вздовж західного краю
            glVertex3d(-half - tileSize * 0.04, 0, -half); glVertex3d(-half - tileSize * 0.04, 0, half);
            glColor3d(0.4, 0.6, 1.0);     // Y — вертикальна у куті (0;0)
            glVertex3d(-half, 0, -half); glVertex3d(-half, tileSize * 0.16, -half);
            // Лінійка масштабу 64 м біля осі X.
            glColor3d(1, 1, 1);
            double bar = tileSize / 4;
            double zBar = -half - tileSize * 0.08;
            glVertex3d(-half, 0, zBar); glVertex3d(-half + bar, 0, zBar);
            glVertex3d(-half, -2, zBar); glVertex3d(-half, 2, zBar);
            glVertex3d(-half + bar, -2, zBar); glVertex3d(-half + bar, 2, zBar);
            glEnd();

            // Дрібні поділки по 64 м на осі X.
            glBegin(GL_LINES);
            glColor3d(0.8, 0.5, 0.5);
            for (int i = 1; i < 4; i++)
            {
                double x = -half + i * tileSize / 4;
                glVertex3d(x, 0, -half - tileSize * 0.045); glVertex3d(x, 0, -half - tileSize * 0.035);
            }
            glEnd();
        }
        finally { glPopAttrib(); }
    }

    /// <summary>Вертикальні шпильки над підписаними контрольними точками.</summary>
    private void DrawMarkers()
    {
        glPushAttrib(GL_CURRENT_BIT | GL_LINE_BIT);
        try
        {
            glLineWidth(2);
            glBegin(GL_LINES);
            glColor3d(1, 0.9, 0.2);
            foreach (var label in labels)
            {
                glVertex3d(label.X, label.Y, label.Z);
                glVertex3d(label.X, label.Y + tileSize * 0.03, label.Z);
            }
            glEnd();
        }
        finally { glPopAttrib(); }
    }

    private (double X, double Y)? ProjectToScreen(double x, double y, double z, int width, int height)
    {
        var (px, py, pz) = Camera.Position;
        double yaw = Camera.YawDegrees * Math.PI / 180, pitch = Camera.PitchDegrees * Math.PI / 180;
        // Напрям погляду з орбітальних кутів: від камери до цілі.
        double fx = -Math.Cos(pitch) * Math.Sin(yaw), fy = -Math.Sin(pitch), fz = -Math.Cos(pitch) * Math.Cos(yaw);
        double rx = Math.Cos(yaw), rz = -Math.Sin(yaw); // right = normalize(cross(forward, worldUp))
        double ux = -fy * rz, uy = fx * rz - fz * rx, uz = fy * rx; // up = cross(right, forward)

        double dx = x - px, dy = y - py, dz = z - pz;
        double vx = dx * rx + dz * rz;
        double vy = dx * ux + dy * uy + dz * uz;
        double vz = dx * fx + dy * fy + dz * fz;
        if (vz <= 0.001) return null;

        double f = 1.0 / Math.Tan(Camera.FovDegrees * Math.PI / 360);
        double aspect = (double)width / height;
        double ndcX = vx * f / aspect / vz, ndcY = vy * f / vz;
        if (Math.Abs(ndcX) > 1.6 || Math.Abs(ndcY) > 1.6) return null;
        return ((ndcX * 0.5 + 0.5) * width, (0.5 - ndcY * 0.5) * height);
    }

    private void DrawLabels(int width, int height, Font font)
    {
        if (fontId == 0) return;
        OpenGL.WGL.SetBitmapFont(fontId);
        glColor3d(1, 0.92, 0.35);
        int spacing = font.Height + 2;
        foreach (var label in labels)
        {
            var screen = ProjectToScreen(label.X, label.Y, label.Z, width, height);
            if (screen == null) continue;
            DrawBitmapText(label.Text, screen.Value.X + 4, height - screen.Value.Y - spacing * 0.4, 0);
        }
    }

    private void DrawHud(int width, int height, Font font)
    {
        if (fontId == 0) return;
        OpenGL.WGL.SetBitmapFont(fontId);
        var lines = new List<string>
        {
            modeLine,
            statsLine,
        };
        if (diagnosticLine.Length > 0) lines.Add(diagnosticLine);
        if (repeatLine.Length > 0) lines.Add(repeatLine);
        lines.Add($"камера: yaw {Camera.YawDegrees:0}°, pitch {Camera.PitchDegrees:0}°, відстань {Camera.Distance:0} м");
        lines.Add("ЛКМ: обертання; колесо: масштаб; R: вид за замовчуванням; T: вид згори");

        int spacing = font.Height + 3;
        int panelWidth = 0;
        foreach (string line in lines)
            panelWidth = Math.Max(panelWidth, TextRenderer.MeasureText(line, font).Width + 20);
        panelWidth = Math.Min(panelWidth, width - 8);

        glEnable(GL_BLEND);
        glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
        glColor4d(0, 0, 0, 0.72);
        glBegin(GL_QUADS);
        glVertex2d(4, height - 4);
        glVertex2d(4, height - 8 - lines.Count * spacing);
        glVertex2d(panelWidth, height - 8 - lines.Count * spacing);
        glVertex2d(panelWidth, height - 4);
        glEnd();
        glDisable(GL_BLEND);

        glColor3d(1, 1, 1);
        for (int i = 0; i < lines.Count; i++)
            DrawBitmapText(lines[i], 10, height - 10 - font.Height - i * spacing, 0);
    }
}
