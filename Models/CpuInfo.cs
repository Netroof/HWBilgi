namespace HardwareInfoApp.Models
{
    public class CpuInfo
    {
        public string Name { get; set; } = string.Empty;
        public string Manufacturer { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public int Cores { get; set; }
        public int LogicalProcessors { get; set; }
        public double MaxClockSpeed { get; set; } // MHz
        public string Architecture { get; set; } = string.Empty;

        public bool IsValid()
        {
            return !string.IsNullOrWhiteSpace(Name) && 
                   Cores > 0 && 
                   LogicalProcessors > 0 && 
                   MaxClockSpeed > 0;
        }

        public List<string> GetValidationErrors()
        {
            var errors = new List<string>();
            
            if (string.IsNullOrWhiteSpace(Name))
                errors.Add("CPU adı boş olamaz.");
            
            if (Cores <= 0)
                errors.Add("CPU çekirdek sayısı 0'dan büyük olmalıdır.");
            
            if (LogicalProcessors <= 0)
                errors.Add("Mantıksal işlemci sayısı 0'dan büyük olmalıdır.");
            
            if (MaxClockSpeed <= 0)
                errors.Add("Maksimum saat hızı 0'dan büyük olmalıdır.");

            return errors;
        }

        public string GetFormattedClockSpeed()
        {
            return MaxClockSpeed >= 1000 
                ? $"{MaxClockSpeed / 1000:F2} GHz" 
                : $"{MaxClockSpeed:F0} MHz";
        }
    }
}