using HardwareInfoApp.Models;

namespace HardwareInfoApp.Repositories
{
    public interface IHardwareInfoRepository
    {
        Task<CpuInfo> GetCpuInfoAsync();
        Task<List<GpuInfo>> GetGpuInfoAsync();
        Task<RamInfo> GetRamInfoAsync();
        Task<MotherboardInfo> GetMotherboardInfoAsync();
        Task<List<StorageInfo>> GetStorageInfoAsync();
        Task<PsuInfo> GetPsuInfoAsync();
        Task<OperatingSystemInfo> GetOperatingSystemInfoAsync();
    }
}