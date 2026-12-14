using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using static OpenGL.GL;
using static OpenGL.WGL;

namespace DiagnosticScene.Rendering;

/// <summary>
/// Растровий текст поверх сцени. Власний бітмап-шрифт: wglUseFontBitmaps
/// для кодів 0–255 (системна сторінка CP1251, тож кирилиця доступна),
/// явна база списків glListBase. Підписи малюються як у світових
/// координатах (прив'язані до позицій), так і у HUD.
/// </summary>
public static class TextOut
{
    private static uint listBase;

    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hObject);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr hObject);

    /// <summary>Створити шрифт у щойно створеному контексті glView.</summary>
    public static void Create(Control view, Font font)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        IntPtr hdc = GetDC(view.Handle);
        try
        {
            IntPtr hfont = font.ToHfont();              // обираємо саме цей шрифт у DC
            IntPtr old = SelectObject(hdc, hfont);
            listBase = glGenLists(256);
            wglUseFontBitmaps(hdc, 0, 255, listBase);   // гліфи для кодів 0–255
            SelectObject(hdc, old);
            DeleteObject(hfont);
        }
        finally
        {
            ReleaseDC(view.Handle, hdc);
        }
    }

    public static void Destroy()
    {
        if (listBase != 0) glDeleteLists(listBase, 256);
        listBase = 0;
    }

    /// <summary>Підпис у світовій точці (растрова позиція перетворюється матрицею сцени).</summary>
    public static void DrawWorld(string text, double x, double y, double z, double r, double g, double b)
    {
        glColor3d(r, g, b);
        glRasterPos3d(x, y, z);
        Draw(text);
    }

    /// <summary>Рядок у екранних координатах (для HUD; потрібен активний ортопроєкції режим).</summary>
    public static void DrawScreen(string text, double x, double y, double r, double g, double b)
    {
        glColor3d(r, g, b);
        glRasterPos2d(x, y);
        Draw(text);
    }

    private static void Draw(string text)
    {
        if (text.Length == 0 || listBase == 0) return;
        byte[] glyphs = Encoding.GetEncoding(1251).GetBytes(text);
        glListBase(listBase);
        glCallLists(glyphs.Length, GL_UNSIGNED_BYTE, glyphs);
    }

    public static string Fixed(double value, int digits = 3) =>
        value.ToString("F" + digits, CultureInfo.InvariantCulture);

    public static string Signed(double value, int digits = 3) =>
        value.ToString("+" + "0." + new string('0', digits) + ";-" + "0." + new string('0', digits), CultureInfo.InvariantCulture);
}
