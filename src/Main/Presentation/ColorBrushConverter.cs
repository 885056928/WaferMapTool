using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
namespace Main.Presentation;
public sealed class ColorBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var brush = (Brush)new BrushConverter().ConvertFromString((string)value)!;
        brush.Freeze(); return brush;
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
