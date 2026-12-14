namespace Work42.Rendering;

/// <summary>Панель профілів висот: середній рядок (вздовж X) і середній стовпець (вздовж Z).</summary>
public sealed class ProfilePanel : Panel
{
    private double[] profileX = Array.Empty<double>();
    private double[] profileZ = Array.Empty<double>();
    private double stepMeters = 4;
    private string caption = "профіль — згенеруйте ландшафт";

    // Межі побудови поточного кадру.
    private double valueMin, valueMax;

    public ProfilePanel()
    {
        DoubleBuffered = true;
        BackColor = Color.FromArgb(24, 26, 32);
        Dock = DockStyle.Fill;
    }

    /// <summary>Оновити профілі по середньому рядку та стовпцю.</summary>
    public void UpdateProfiles(double[,] heights, double tileSizeMeters)
    {
        int size = heights.GetLength(0), middle = size / 2;
        stepMeters = tileSizeMeters / (size - 1);
        profileX = new double[size];
        profileZ = new double[size];
        for (int i = 0; i < size; i++)
        {
            profileX[i] = heights[i, middle];
            profileZ[i] = heights[middle, i];
        }
        valueMin = Math.Min(profileX.Min(), profileZ.Min());
        valueMax = Math.Max(profileX.Max(), profileZ.Max());
        if (valueMax - valueMin < 1e-9) valueMax = valueMin + 1;
        caption = $"профіль: рядок z={middle} (синій) і стовпець x={middle} (зелений)";
        Invalidate();
    }

    private float MapX(int i) => 38f + (float)(i / (double)(profileX.Length - 1)) * (Width - 52f);
    private float MapY(double h) => (Height - 32f) - (float)((h - valueMin) / (valueMax - valueMin)) * (Height - 44f);

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.Clear(BackColor);
        if (profileX.Length == 0)
        {
            using var font = new Font("Segoe UI", 9, FontStyle.Italic);
            g.DrawString(caption, font, Brushes.Gray, 10, 10);
            return;
        }

        using var small = new Font("Consolas", 8);
        int left = 38, right = Width - 16, top = 8, bottom = Height - 32;
        for (int k = 0; k <= 4; k++)
        {
            double h = valueMin + (valueMax - valueMin) * k / 4;
            float y = MapY(h);
            g.DrawLine(new Pen(Color.FromArgb(45, 45, 52)), left, y, right, y);
            g.DrawString(h.ToString("0.#"), small, Brushes.Gray, 2, y - 6);
        }

        DrawPolyline(g, profileZ, Color.FromArgb(120, 230, 130), 1);
        DrawPolyline(g, profileX, Color.FromArgb(90, 150, 255), 2);

        int maxIndex = Array.IndexOf(profileX, profileX.Max());
        g.DrawString($"макс {profileX[maxIndex]:0.##} м", small, Brushes.White, Math.Min(MapX(maxIndex) - 24, right - 90), Math.Max(top, MapY(profileX[maxIndex]) - 15));
        g.DrawString($"мін {profileX.Min():0.##} м", small, Brushes.White, left, bottom + 2);
        g.DrawString("x, м", small, Brushes.Gray, right - 28, bottom + 2);
        g.DrawString("h, м", small, Brushes.Gray, 2, top);

        using var captionFont = new Font("Consolas", 8, FontStyle.Bold);
        g.DrawString(caption, captionFont, Brushes.White, 8, Height - 16);
    }

    private void DrawPolyline(Graphics g, double[] profile, Color color, int width)
    {
        using var pen = new Pen(color, width);
        var points = new PointF[profile.Length];
        for (int i = 0; i < profile.Length; i++)
            points[i] = new PointF(MapX(i), MapY(profile[i]));
        g.DrawLines(pen, points);
    }
}
