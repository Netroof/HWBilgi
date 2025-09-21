namespace HardwareInfoApp.Models
{
    public class MotherboardInfo
    {
        public string Manufacturer { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public string SerialNumber { get; set; } = string.Empty;
        public string BiosVersion { get; set; } = string.Empty;
        public string BiosManufacturer { get; set; } = string.Empty;

        public bool IsValid()
        {
            return !string.IsNullOrWhiteSpace(Manufacturer) || !string.IsNullOrWhiteSpace(Model);
        }

        public List<string> GetValidationErrors()
        {
            var errors = new List<string>();
            
            if (string.IsNullOrWhiteSpace(Manufacturer) && string.IsNullOrWhiteSpace(Model))
                errors.Add("Anakart üreticisi veya modeli belirtilmelidir.");

            return errors;
        }

        public string GetDisplayName()
        {
            if (!string.IsNullOrWhiteSpace(Manufacturer) && !string.IsNullOrWhiteSpace(Model))
                return $"{Manufacturer} {Model}";
            else if (!string.IsNullOrWhiteSpace(Manufacturer))
                return Manufacturer;
            else if (!string.IsNullOrWhiteSpace(Model))
                return Model;
            else
                return "Bilinmiyor";
        }
    }
}