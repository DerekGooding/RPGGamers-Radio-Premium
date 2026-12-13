using System.Globalization;
using System.Windows.Data;

namespace GamerRadio.Helpers;

/// <summary>
/// Scales a size (e.g. a page's width) by <see cref="Factor"/>, clamped to Min..Max.
/// Used for text that grows and shrinks with the window.
/// </summary>
public class ScaleConverter : IValueConverter
{
    public double Factor { get; set; } = 1;
    public double Min { get; set; }
    public double Max { get; set; } = double.MaxValue;

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is double size && size > 0 ? Math.Clamp(size * Factor, Min, Max) : Min;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
