using System.Globalization;
using System.Windows.Data;

namespace GamerRadio.Helpers;

/// <summary>
/// Picks <see cref="TrueValue"/> or <see cref="FalseValue"/> from a bool, a count (non-zero),
/// a string (non-empty) or any other object (non-null),
/// e.g. a Play/Pause icon or a filled/outlined star. Declared per use in XAML resources.
/// </summary>
public class BoolToObjectConverter : IValueConverter
{
    public object? TrueValue { get; set; }

    public object? FalseValue { get; set; }

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        bool flag = value switch
        {
            bool b => b,
            int i => i != 0,
            string s => s.Length > 0,
            null => false,
            _ => true,
        };
        return flag ? TrueValue : FalseValue;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
