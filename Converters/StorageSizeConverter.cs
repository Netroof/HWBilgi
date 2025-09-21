using System.Globalization;
using System.Windows.Data;

namespace HardwareInfoApp
{
    public class StorageSizeConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is long size)
            {
                const long TB = 1024L * 1024 * 1024 * 1024;
                const long GB = 1024L * 1024 * 1024;
                const long MB = 1024L * 1024;
                
                if (size >= TB)
                    return $"{size / (double)TB:F2} TB";
                else if (size >= GB)
                    return $"{size / (double)GB:F0} GB";
                else if (size >= MB)
                    return $"{size / (double)MB:F0} MB";
                else
                    return $"{size} Bytes";
            }
            return "0 Bytes";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}