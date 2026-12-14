namespace Work42.Terrain;

/// <summary>Статистика карти висот для дослідження параметрів.</summary>
public static class MapStatistics
{
    public sealed record Stats(double InteriorGradient, double BoundaryGradient);

    /// <summary>Середній модуль градієнта (м/м) у центральній області та в крайовій смузі.</summary>
    public static Stats Compute(double[,] heights, double tileSize)
    {
        int size = heights.GetLength(0), last = size - 1;
        double spacing = tileSize / last;
        double interiorSum = 0; long interiorCount = 0;
        double boundarySum = 0; long boundaryCount = 0;

        for (int x = 0; x < size; x++)
            for (int z = 0; z < size; z++)
            {
                int right = Math.Min(last, x + 1), left = Math.Max(0, x - 1);
                int front = Math.Min(last, z + 1), back = Math.Max(0, z - 1);
                double gx = (heights[right, z] - heights[left, z]) / ((right - left) * spacing);
                double gz = (heights[x, front] - heights[x, back]) / ((front - back) * spacing);
                double magnitude = Math.Sqrt(gx * gx + gz * gz);
                bool boundary = x == 0 || z == 0 || x == last || z == last || x <= 2 || z <= 2 || x >= last - 2 || z >= last - 2;
                if (boundary) { boundarySum += magnitude; boundaryCount++; }
                else { interiorSum += magnitude; interiorCount++; }
            }

        return new Stats(interiorCount == 0 ? 0 : interiorSum / interiorCount,
            boundaryCount == 0 ? 0 : boundarySum / boundaryCount);
    }
}
