namespace Work42.Rendering;

/// <summary>Панель зображення карти висот із підписаними межами діапазону.</summary>
public sealed class HeightmapPanel : Panel
{
    private Bitmap? image;
    private string caption = "карта висот — згенеруйте ландшафт";

    public HeightmapPanel()
    {
        DoubleBuffered = true;
        BackColor = Color.FromArgb(24, 26, 32);
        Dock = DockStyle.Fill;
    }

    /// <summary>Оновити зображення карти висот (відтінки сірого) та підпис.</summary>
    public void UpdateMap(double[,] heights, double tileSizeMeters)
    {
        int size = heights.GetLength(0);
        double min = double.PositiveInfinity, max = double.NegativeInfinity;
        foreach (double h in heights) { min = Math.Min(min, h); max = Math.Max(max, h); }
        double range = max > min ? max - min : 1;

        var result = new Bitmap(size, size);
        for (int x = 0; x < size; x++)
            for (int z = 0; z < size; z++)
            {
                int level = (int)Math.Round((heights[x, z] - min) / range * 255.0);
                result.SetPixel(x, z, Color.FromArgb(level, level, level));
            }
        image?.Dispose();
        image = result;
        caption = $"карта висот {size}×{size}  ·  мін {min:0.##} м  ·  макс {max:0.##} м";
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.Clear(BackColor);
        if (image == null)
        {
            using var font = new Font("Segoe UI", 9, FontStyle.Italic);
            g.DrawString(caption, font, Brushes.Gray, 10, 10);
            return;
        }
        int margin = 8;
        int side = Math.Min(Width, Height) - margin * 2 - 18;
        var rect = new Rectangle(margin, margin, side, side);
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
        g.DrawImage(image, rect);
        g.DrawRectangle(Pens.DimGray, rect);

        using var captionFont = new Font("Consolas", 9, FontStyle.Bold);
        g.DrawString(caption, captionFont, Brushes.White, 8, Height - 20);
    }
}
