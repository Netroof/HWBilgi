namespace HardwareInfoApp.Models
{
    public class HardwareInfoModel
    {
        public CpuInfo? Cpu { get; set; }
        public List<GpuInfo> Gpus { get; set; } = new List<GpuInfo>();
        public RamInfo? Ram { get; set; }
        public MotherboardInfo? Motherboard { get; set; }
        public List<StorageInfo> StorageDevices { get; set; } = new List<StorageInfo>();
        public PsuInfo? Psu { get; set; }
        public OperatingSystemInfo? OperatingSystem { get; set; }
        public DateTime LastUpdated { get; set; }

        public bool IsValid()
        {
            return Cpu != null || Gpus.Any() || Ram != null || 
                   Motherboard != null || StorageDevices.Any() || Psu != null;
        }

        public List<string> GetValidationErrors()
        {
            var errors = new List<string>();
            
            if (!IsValid())
            {
                errors.Add("En az bir donanım bileşeni bilgisi mevcut olmalıdır.");
            }

            if (LastUpdated == default)
            {
                errors.Add("Son güncelleme tarihi geçerli olmalıdır.");
            }

            return errors;
        }
    }
}