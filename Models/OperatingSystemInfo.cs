namespace HardwareInfoApp.Models
{
    public class OperatingSystemInfo
    {
        public string Name { get; set; } = string.Empty;
        public string Version { get; set; } = string.Empty;
        public string BuildNumber { get; set; } = string.Empty;
        public string Architecture { get; set; } = string.Empty;
        public string ServicePack { get; set; } = string.Empty;
        public DateTime InstallDate { get; set; }
        public string RegisteredUser { get; set; } = string.Empty;
        public string Organization { get; set; } = string.Empty;
    }
}