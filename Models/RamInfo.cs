namespace HardwareInfoApp.Models
{
    public class RamInfo
    {
        public long TotalMemory { get; set; } // Bytes
        public long AvailableMemory { get; set; } // Bytes
        public List<RamModule> Modules { get; set; } = new List<RamModule>();

        public bool IsValid()
        {
            return TotalMemory > 0 && AvailableMemory >= 0 && AvailableMemory <= TotalMemory;
        }

        public List<string> GetValidationErrors()
        {
            var errors = new List<string>();
            
            if (TotalMemory <= 0)
                errors.Add("Toplam bellek miktarı 0'dan büyük olmalıdır.");
            
            if (AvailableMemory < 0)
                errors.Add("Kullanılabilir bellek miktarı negatif olamaz.");
            
            if (AvailableMemory > TotalMemory)
                errors.Add("Kullanılabilir bellek toplam bellekten fazla olamaz.");

            return errors;
        }

        public string GetFormattedTotalMemory()
        {
            return FormatMemorySize(TotalMemory);
        }

        public string GetFormattedAvailableMemory()
        {
            return FormatMemorySize(AvailableMemory);
        }

        public double GetUsagePercentage()
        {
            if (TotalMemory == 0) return 0;
            return ((double)(TotalMemory - AvailableMemory) / TotalMemory) * 100;
        }

        private static string FormatMemorySize(long bytes)
        {
            const long GB = 1024 * 1024 * 1024;
            const long MB = 1024 * 1024;
            
            if (bytes >= GB)
                return $"{bytes / (double)GB:F2} GB";
            else if (bytes >= MB)
                return $"{bytes / (double)MB:F0} MB";
            else
                return $"{bytes} Bytes";
        }
    }
}