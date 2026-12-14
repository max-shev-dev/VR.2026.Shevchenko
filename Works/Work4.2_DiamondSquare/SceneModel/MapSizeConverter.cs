using System.ComponentModel;
using System.Globalization;

namespace Work42.SceneModel;

/// <summary>
/// Випадаючий список допустимих розмірів карти замість вільного вводу числа.
/// Користувач у PropertyGrid не може ввести неприпустимий розмір; повна перевірка
/// параметрів лишається в DiamondSquareGenerator.Validate як страховка
/// для програмних викликів.
/// </summary>
public sealed class MapSizeConverter : TypeConverter
{
    /// <summary>Дозволені розміри: N-1 = 32, 64, 128, 256, 512, 1024 — степені двійки.</summary>
    public static readonly int[] AllowedSizes = [33, 65, 129, 257, 513, 1025];

    public override bool GetStandardValuesSupported(ITypeDescriptorContext? context) => true;

    /// <summary>Список закритий: ввести довільне число в сітці властивостей неможливо.</summary>
    public override bool GetStandardValuesExclusive(ITypeDescriptorContext? context) => true;

    public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext? context) =>
        new StandardValuesCollection(AllowedSizes);

    public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType) =>
        sourceType == typeof(string) || base.CanConvertFrom(context, sourceType);

    /// <summary>Страховка на випадок текстового вводу: лише значення зі списку.</summary>
    public override object ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value)
    {
        if (value is string text &&
            int.TryParse(text, NumberStyles.Integer, culture ?? CultureInfo.InvariantCulture, out int size) &&
            Array.IndexOf(AllowedSizes, size) >= 0)
            return size;
        throw new FormatException(
            $"Розмір карти має бути одним із значень: {string.Join(", ", AllowedSizes)} (N-1 — степінь двійки).");
    }
}
