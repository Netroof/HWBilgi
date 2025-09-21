namespace HardwareInfoApp.Models
{
    public class StorageInfo
    {
        public string Name { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public string Manufacturer { get; set; } = string.Empty;
        public long Size { get; set; } // Bytes
        public string MediaType { get; set; } = string.Empty; // HDD/SSD
        public string InterfaceType { get; set; } = string.Empty;
        public string HealthStatus { get; set; } = string.Empty;

        public bool IsValid()
        {
            return !string.IsNullOrWhiteSpace(Name) && Size > 0;
        }

        public List<string> GetValidationErrors()
        {
            var errors = new List<string>();
            
            if (string.IsNullOrWhiteSpace(Name))
                errors.Add("Depolama cihazı adı boş olamaz.");
            
            if (Size <= 0)
                errors.Add("Depolama cihazı boyutu 0'dan büyük olmalıdır.");

            return errors;
        }

        public string GetFormattedSize()
        {
            const long TB = 1024L * 1024 * 1024 * 1024;
            const long GB = 1024L * 1024 * 1024;
            const long MB = 1024L * 1024;
            
            if (Size >= TB)
                return $"{Size / (double)TB:F2} TB";
            else if (Size >= GB)
                return $"{Size / (double)GB:F0} GB";
            else if (Size >= MB)
                return $"{Size / (double)MB:F0} MB";
            else
                return $"{Size} Bytes";
        }

        public string GetDisplayName()
        {
            if (!string.IsNullOrWhiteSpace(Model))
                return Model;
            else if (!string.IsNullOrWhiteSpace(Name))
                return Name;
            else
                return "Bilinmeyen Depolama Cihazı";
        }

        public bool IsSsd()
        {
            return MediaType.ToUpperInvariant().Contains("SSD") || 
                   MediaType.ToUpperInvariant().Contains("SOLID");
        }
    }
}