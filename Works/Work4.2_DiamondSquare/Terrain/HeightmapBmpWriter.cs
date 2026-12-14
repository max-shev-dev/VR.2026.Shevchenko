namespace Work42.Terrain;

/// <summary>Власний запис grayscale BMP-карти висот (24 біти на піксель, без зовнішніх бібліотек).</summary>
public static class HeightmapBmpWriter
{
    /// <summary>Записати карту висот як відтінки сірої: 0 — мін, 255 — макс. Яскравість лінійна.</summary>
    public static void Write(string path, double[,] heights)
    {
        int width = heights.GetLength(0), height = heights.GetLength(1);
        double min = double.PositiveInfinity, max = double.NegativeInfinity;
        foreach (double h in heights) { min = Math.Min(min, h); max = Math.Max(max, h); }
        double range = max > min ? max - min : 1;

        int stride = (width * 3 + 3) & ~3;
        int pixelBytes = stride * height;
        int fileSize = 54 + pixelBytes;

        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write);
        using var writer = new BinaryWriter(stream);
        // BITMAPFILEHEADER
        writer.Write((byte)'B'); writer.Write((byte)'M');
        writer.Write(fileSize);
        writer.Write(0);
        writer.Write(54);
        // BITMAPINFOHEADER
        writer.Write(40);
        writer.Write(width);
        writer.Write(height);
        writer.Write((short)1);
        writer.Write((short)24);
        writer.Write(0);
        writer.Write(pixelBytes);
        writer.Write(0);
        writer.Write(0);
        writer.Write(0);
        writer.Write(0);

        var row = new byte[stride];
        for (int z = height - 1; z >= 0; z--) // BMP записується знизу догори
        {
            Array.Clear(row);
            for (int x = 0; x < width; x++)
            {
                byte level = (byte)Math.Round((heights[x, z] - min) / range * 255.0);
                int i = x * 3;
                row[i] = (byte)level; row[i + 1] = (byte)level; row[i + 2] = (byte)level;
            }
            writer.Write(row);
        }
    }
}
