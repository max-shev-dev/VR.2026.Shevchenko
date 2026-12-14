using static OpenGL.GL;
using static OpenGL.GLU;

namespace DiagnosticScene.UI;

/// <summary>Орбітальна камера — похідні дані відображення: обертання мишею
/// та масштаб колесом не змінюють стан моделі і журналу.</summary>
public partial class MainForm
{
    /// <summary>Застосувати поточну камеру до контексту (після очищення кадру).</summary>
    private void ApplyCamera(int width, int height)
    {
        double azimuth = cameraAzimuth * Math.PI / 180;
        double elevation = cameraElevation * Math.PI / 180;
        double cx = TargetX + cameraDistance * Math.Cos(elevation) * Math.Cos(azimuth);
        double cy = TargetY + cameraDistance * Math.Sin(elevation);
        double cz = TargetZ + cameraDistance * Math.Cos(elevation) * Math.Sin(azimuth);

        glViewport(0, 0, width, height);
        glMatrixMode(GL_PROJECTION);
        glLoadIdentity();
        gluPerspective(45, (double)width / height, 0.05, 100);
        glMatrixMode(GL_MODELVIEW);
        glLoadIdentity();
        gluLookAt(cx, cy, cz, TargetX, TargetY, TargetZ, 0, 1, 0);
    }

    private void ViewMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) lastMouse = e.Location;
    }

    private void ViewMouseMove(object? sender, MouseEventArgs e)
    {
        if (lastMouse is not { } previous) return;
        cameraAzimuth += (e.X - previous.X) * 0.4;
        cameraElevation = Math.Clamp(cameraElevation + (e.Y - previous.Y) * 0.3, -5, 85);
        lastMouse = e.Location;
        ((OpenGL.glView)sender!).Invalidate();
    }

    private void ViewMouseWheel(object? sender, MouseEventArgs e)
    {
        cameraDistance = Math.Clamp(cameraDistance * (e.Delta > 0 ? 0.9 : 1.1), 2, 40);
        ((OpenGL.glView)sender!).Invalidate();
    }
}
