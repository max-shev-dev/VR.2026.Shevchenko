namespace Work42.Rendering;

/// <summary>Простий орбітальний стан камери навколо цілі.</summary>
public sealed class OrbitCamera
{
    public double YawDegrees { get; set; } = -35;
    public double PitchDegrees { get; set; } = 32;
    public double Distance { get; set; } = 400;
    public double FovDegrees { get; init; } = 45;

    public (double X, double Y, double Z) Target { get; set; } = (0, 0, 0);
    public double MinDistance { get; set; } = 20;
    public double MaxDistance { get; set; } = 1200;

    public (double X, double Y, double Z) Position
    {
        get
        {
            double yaw = YawDegrees * Math.PI / 180;
            double pitch = PitchDegrees * Math.PI / 180;
            return (Target.X + Distance * Math.Cos(pitch) * Math.Sin(yaw),
                    Target.Y + Distance * Math.Sin(pitch),
                    Target.Z + Distance * Math.Cos(pitch) * Math.Cos(yaw));
        }
    }

    public void Orbit(int deltaX, int deltaY)
    {
        YawDegrees += deltaX * 0.35;
        PitchDegrees = Math.Clamp(PitchDegrees + deltaY * 0.3, -8, 88);
    }

    public void Zoom(int wheelDelta)
    {
        Distance = Math.Clamp(Distance * (wheelDelta > 0 ? 0.88 : 1.14), MinDistance, MaxDistance);
    }

    public void Reset(double distance)
    {
        YawDegrees = -35; PitchDegrees = 32; Distance = distance;
    }

    public void TopView(double distance)
    {
        YawDegrees = -90; PitchDegrees = 87; Distance = distance;
    }
}
