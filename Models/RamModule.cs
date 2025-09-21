namespace HardwareInfoApp.Models
{
    public class RamModule
    {
        public string Manufacturer { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public long Capacity { get; set; } // Bytes
        public int Speed { get; set; } // MHz
        public string FormFactor { get; set; } = string.Empty;
        public string BankLabel { get; set; } = string.Empty;
        public string MemoryType { get; set; } = string.Empty; // DDR4, DDR5, etc.
        public string PartNumber { get; set; } = string.Empty;
        public int ConfiguredClockSpeed { get; set; } // MHz

        public bool IsValid()
        {
            return Capacity > 0 && Speed > 0;
        }

        public List<string> GetValidationErrors()
        {
            var errors = new List<string>();
            
            if (Capacity <= 0)
                errors.Add("RAM modülü kapasitesi 0'dan büyük olmalıdır.");
            
            if (Speed <= 0)
                errors.Add("RAM modülü hızı 0'dan büyük olmalıdır.");

            return errors;
        }

        public string GetFormattedCapacity()
        {
            const long GB = 1024L * 1024 * 1024;
            const long MB = 1024L * 1024;
            
            if (Capacity >= GB)
                return $"{Capacity / (double)GB:F0} GB";
            else if (Capacity >= MB)
                return $"{Capacity / (double)MB:F0} MB";
            else
                return $"{Capacity} Bytes";
        }

        public string GetDisplayName()
        {
            var parts = new List<string>();
            
            if (!string.IsNullOrWhiteSpace(Manufacturer))
                parts.Add(Manufacturer);
            
            if (!string.IsNullOrWhiteSpace(Model))
                parts.Add(Model);
            
            parts.Add(GetFormattedCapacity());
            
            if (Speed > 0)
                parts.Add($"{Speed} MHz");

            return string.Join(" ", parts);
        }

        public string GetFormattedSpeed()
        {
            if (ConfiguredClockSpeed > 0 && ConfiguredClockSpeed != Speed)
                return $"{Speed} MHz (Configured: {ConfiguredClockSpeed} MHz)";
            else
                return $"{Speed} MHz";
        }
    }
}