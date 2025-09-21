namespace HardwareInfoApp.Models
{
    public class PsuInfo
    {
        public string Name { get; set; } = string.Empty;
        public string Manufacturer { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public int? Wattage { get; set; }
        public bool IsDetected { get; set; }

        public bool IsValid()
        {
            return IsDetected && (!string.IsNullOrWhiteSpace(Name) || !string.IsNullOrWhiteSpace(Model));
        }

        public List<string> GetValidationErrors()
        {
            var errors = new List<string>();
            
            if (!IsDetected)
                errors.Add("PSU tespit edilemedi.");
            else if (string.IsNullOrWhiteSpace(Name) && string.IsNullOrWhiteSpace(Model))
                errors.Add("PSU adı veya modeli belirtilmelidir.");

            if (Wattage.HasValue && Wattage.Value <= 0)
                errors.Add("PSU gücü 0'dan büyük olmalıdır.");

            return errors;
        }

        public string GetDisplayName()
        {
            if (!IsDetected)
                return "PSU Tespit Edilemedi";
            
            if (!string.IsNullOrWhiteSpace(Model))
                return Model;
            else if (!string.IsNullOrWhiteSpace(Name))
                return Name;
            else
                return "Bilinmeyen PSU";
        }

        public string GetFormattedWattage()
        {
            return Wattage.HasValue ? $"{Wattage.Value}W" : "Bilinmiyor";
        }
    }
}