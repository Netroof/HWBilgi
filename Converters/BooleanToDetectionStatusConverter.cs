using System.Globalization;
using System.Windows.Data;

namespace HardwareInfoApp
{
    public class BooleanToDetectionStatusConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool isDetected)
            {
                return isDetected ? "Tespit Edildi" : "Tespit Edilemedi";
            }
            return "Bilinmiyor";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}