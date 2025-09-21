namespace HardwareInfoApp.Models
{
    public class GpuInfo
    {
        public string Name { get; set; } = string.Empty;
        public string Manufacturer { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public long MemorySize { get; set; } // Bytes
        public string DriverVersion { get; set; } = string.Empty;
        public string AdapterType { get; set; } = string.Empty;

        public bool IsValid()
        {
            return !string.IsNullOrWhiteSpace(Name);
        }

        public List<string> GetValidationErrors()
        {
            var errors = new List<string>();
            
            if (string.IsNullOrWhiteSpace(Name))
                errors.Add("GPU adı boş olamaz.");

            if (MemorySize < 0)
                errors.Add("GPU bellek boyutu negatif olamaz.");

            return errors;
        }

        public string GetFormattedMemorySize()
        {
            if (MemorySize == 0) return "Bilinmiyor";
            
            const long GB = 1024 * 1024 * 1024;
            const long MB = 1024 * 1024;
            
            if (MemorySize >= GB)
                return $"{MemorySize / (double)GB:F1} GB";
            else if (MemorySize >= MB)
                return $"{MemorySize / (double)MB:F0} MB";
            else
                return $"{MemorySize} Bytes";
        }
    }
}