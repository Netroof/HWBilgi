using HardwareInfoApp.Models;

namespace HardwareInfoApp.Services
{
    public interface IHardwareInfoService
    {
        Task<HardwareInfoModel> GetAllHardwareInfoAsync();
        Task RefreshHardwareInfoAsync();
        Task RefreshHardwareInfoAsync(IProgress<string>? progress = null);
        Task<bool> SaveToFileAsync(HardwareInfoModel info, string filePath);
    }
}