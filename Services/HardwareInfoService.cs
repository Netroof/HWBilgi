using HardwareInfoApp.Models;
using HardwareInfoApp.Repositories;
using System.Text;

namespace HardwareInfoApp.Services
{
    public class HardwareInfoService : IHardwareInfoService
    {
        private readonly IHardwareInfoRepository _repository;
        private HardwareInfoModel? _cachedHardwareInfo;
        private DateTime _lastCacheUpdate = DateTime.MinValue;
        private readonly TimeSpan _cacheExpiration = TimeSpan.FromMinutes(5);

        public HardwareInfoService(IHardwareInfoRepository repository)
        {
            _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        }

        public async Task<HardwareInfoModel> GetAllHardwareInfoAsync()
        {
            // Check if we have valid cached data
            if (_cachedHardwareInfo != null && 
                DateTime.Now - _lastCacheUpdate < _cacheExpiration)
            {
                return _cachedHardwareInfo;
            }

            // Collect all hardware information in parallel for better performance
            var cpuTask = GetCpuInfoSafeAsync();
            var gpuTask = GetGpuInfoSafeAsync();
            var ramTask = GetRamInfoSafeAsync();
            var motherboardTask = GetMotherboardInfoSafeAsync();
            var storageTask = GetStorageInfoSafeAsync();
            var psuTask = GetPsuInfoSafeAsync();
            var osTask = GetOperatingSystemInfoSafeAsync();

            // Wait for all tasks to complete
            await Task.WhenAll(cpuTask, gpuTask, ramTask, motherboardTask, storageTask, psuTask, osTask);

            // Create the hardware info model with results
            var hardwareInfo = new HardwareInfoModel
            {
                Cpu = await cpuTask,
                Gpus = await gpuTask,
                Ram = await ramTask,
                Motherboard = await motherboardTask,
                StorageDevices = await storageTask,
                Psu = await psuTask,
                OperatingSystem = await osTask,
                LastUpdated = DateTime.Now
            };

            // Validate that we have at least some hardware information
            if (!hardwareInfo.IsValid())
            {
                throw new HardwareInfoException(
                    "Hiçbir donanım bileşeni bilgisi alınamadı",
                    HardwareComponent.Cpu,
                    ErrorSeverity.Error);
            }

            // Cache the result
            _cachedHardwareInfo = hardwareInfo;
            _lastCacheUpdate = DateTime.Now;

            return hardwareInfo;
        }

        public async Task RefreshHardwareInfoAsync()
        {
            // Clear cache to force refresh
            _cachedHardwareInfo = null;
            _lastCacheUpdate = DateTime.MinValue;

            // Get fresh data
            await GetAllHardwareInfoAsync();
        }

        public async Task RefreshHardwareInfoAsync(IProgress<string>? progress = null)
        {
            try
            {
                progress?.Report("Cache temizleniyor...");
                
                // Clear cache to force refresh
                _cachedHardwareInfo = null;
                _lastCacheUpdate = DateTime.MinValue;

                progress?.Report("Donanım bilgileri toplanıyor...");
                
                // Get fresh data with progress tracking
                await GetAllHardwareInfoWithProgressAsync(progress);
                
                progress?.Report("Yenileme tamamlandı.");
            }
            catch (Exception ex)
            {
                progress?.Report($"Yenileme hatası: {ex.Message}");
                throw;
            }
        }

        private async Task<HardwareInfoModel> GetAllHardwareInfoWithProgressAsync(IProgress<string>? progress = null)
        {
            progress?.Report("CPU bilgileri alınıyor...");
            var cpuTask = GetCpuInfoSafeAsync();
            
            progress?.Report("GPU bilgileri alınıyor...");
            var gpuTask = GetGpuInfoSafeAsync();
            
            progress?.Report("RAM bilgileri alınıyor...");
            var ramTask = GetRamInfoSafeAsync();
            
            progress?.Report("Anakart bilgileri alınıyor...");
            var motherboardTask = GetMotherboardInfoSafeAsync();
            
            progress?.Report("Depolama bilgileri alınıyor...");
            var storageTask = GetStorageInfoSafeAsync();
            
            progress?.Report("PSU bilgileri alınıyor...");
            var psuTask = GetPsuInfoSafeAsync();

            progress?.Report("Tüm bilgiler bekleniyor...");
            await Task.WhenAll(cpuTask, gpuTask, ramTask, motherboardTask, storageTask, psuTask);

            progress?.Report("Sonuçlar birleştiriliyor...");
            var hardwareInfo = new HardwareInfoModel
            {
                Cpu = await cpuTask,
                Gpus = await gpuTask,
                Ram = await ramTask,
                Motherboard = await motherboardTask,
                StorageDevices = await storageTask,
                Psu = await psuTask,
                LastUpdated = DateTime.Now
            };

            if (!hardwareInfo.IsValid())
            {
                throw new HardwareInfoException(
                    "Hiçbir donanım bileşeni bilgisi alınamadı",
                    HardwareComponent.Cpu,
                    ErrorSeverity.Error);
            }

            _cachedHardwareInfo = hardwareInfo;
            _lastCacheUpdate = DateTime.Now;

            return hardwareInfo;
        }

        public async Task<bool> SaveToFileAsync(HardwareInfoModel info, string filePath)
        {
            try
            {
                if (info == null)
                    throw new ArgumentNullException(nameof(info));

                if (string.IsNullOrWhiteSpace(filePath))
                    throw new ArgumentException("Dosya yolu boş olamaz", nameof(filePath));

                var content = FormatHardwareInfoAsText(info);
                await System.IO.File.WriteAllTextAsync(filePath, content, System.Text.Encoding.UTF8);
                
                return true;
            }
            catch (Exception ex)
            {
                throw new HardwareInfoException(
                    $"Dosya kaydetme hatası: {ex.Message}",
                    ex,
                    HardwareComponent.Cpu, // Generic component for file operations
                    ErrorSeverity.Error);
            }
        }



        private async Task<CpuInfo?> GetCpuInfoSafeAsync()
        {
            try
            {
                return await _repository.GetCpuInfoAsync();
            }
            catch (HardwareInfoException ex) when (ex.Severity != ErrorSeverity.Critical)
            {
                // Log warning but continue with partial data
                System.Diagnostics.Debug.WriteLine($"CPU bilgisi alınamadı: {ex.Message}");
                return null;
            }
            catch (Exception ex)
            {
                // Handle unexpected exceptions
                System.Diagnostics.Debug.WriteLine($"CPU bilgisi alınırken beklenmeyen hata: {ex.Message}");
                return null;
            }
        }

        private async Task<List<GpuInfo>> GetGpuInfoSafeAsync()
        {
            try
            {
                return await _repository.GetGpuInfoAsync();
            }
            catch (HardwareInfoException ex) when (ex.Severity != ErrorSeverity.Critical)
            {
                System.Diagnostics.Debug.WriteLine($"GPU bilgisi alınamadı: {ex.Message}");
                return new List<GpuInfo>();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"GPU bilgisi alınırken beklenmeyen hata: {ex.Message}");
                return new List<GpuInfo>();
            }
        }

        private async Task<RamInfo?> GetRamInfoSafeAsync()
        {
            try
            {
                return await _repository.GetRamInfoAsync();
            }
            catch (HardwareInfoException ex) when (ex.Severity != ErrorSeverity.Critical)
            {
                System.Diagnostics.Debug.WriteLine($"RAM bilgisi alınamadı: {ex.Message}");
                return null;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"RAM bilgisi alınırken beklenmeyen hata: {ex.Message}");
                return null;
            }
        }

        private async Task<MotherboardInfo?> GetMotherboardInfoSafeAsync()
        {
            try
            {
                return await _repository.GetMotherboardInfoAsync();
            }
            catch (HardwareInfoException ex) when (ex.Severity != ErrorSeverity.Critical)
            {
                System.Diagnostics.Debug.WriteLine($"Anakart bilgisi alınamadı: {ex.Message}");
                return null;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Anakart bilgisi alınırken beklenmeyen hata: {ex.Message}");
                return null;
            }
        }

        private async Task<List<StorageInfo>> GetStorageInfoSafeAsync()
        {
            try
            {
                return await _repository.GetStorageInfoAsync();
            }
            catch (HardwareInfoException ex) when (ex.Severity != ErrorSeverity.Critical)
            {
                System.Diagnostics.Debug.WriteLine($"Depolama bilgisi alınamadı: {ex.Message}");
                return new List<StorageInfo>();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Depolama bilgisi alınırken beklenmeyen hata: {ex.Message}");
                return new List<StorageInfo>();
            }
        }

        private async Task<PsuInfo?> GetPsuInfoSafeAsync()
        {
            try
            {
                return await _repository.GetPsuInfoAsync();
            }
            catch (HardwareInfoException ex) when (ex.Severity != ErrorSeverity.Critical)
            {
                System.Diagnostics.Debug.WriteLine($"PSU bilgisi alınamadı: {ex.Message}");
                return null;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"PSU bilgisi alınırken beklenmeyen hata: {ex.Message}");
                return null;
            }
        }

        private async Task<OperatingSystemInfo?> GetOperatingSystemInfoSafeAsync()
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("İşletim sistemi bilgisi alınmaya çalışılıyor...");
                var result = await _repository.GetOperatingSystemInfoAsync();
                System.Diagnostics.Debug.WriteLine($"İşletim sistemi bilgisi başarıyla alındı: {result?.Name}");
                return result;
            }
            catch (HardwareInfoException ex) when (ex.Severity != ErrorSeverity.Critical)
            {
                System.Diagnostics.Debug.WriteLine($"İşletim sistemi bilgisi alınamadı (HardwareInfoException): {ex.Message}");
                return null;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"İşletim sistemi bilgisi alınırken beklenmeyen hata: {ex.Message}");
                return null;
            }
        }

        private static string FormatHardwareInfoAsText(HardwareInfoModel info)
        {
            var content = new System.Text.StringBuilder();
            
            content.AppendLine("=== DONANIM BİLGİLERİ ===");
            content.AppendLine($"Tarih: {info.LastUpdated:dd.MM.yyyy HH:mm:ss}");
            content.AppendLine();

            // CPU Information
            if (info.Cpu != null)
            {
                content.AppendLine("--- İŞLEMCİ (CPU) ---");
                content.AppendLine($"Ad: {info.Cpu.Name}");
                content.AppendLine($"Üretici: {info.Cpu.Manufacturer}");
                content.AppendLine($"Model: {info.Cpu.Model}");
                content.AppendLine($"Çekirdek Sayısı: {info.Cpu.Cores}");
                content.AppendLine($"Mantıksal İşlemci: {info.Cpu.LogicalProcessors}");
                content.AppendLine($"Maksimum Hız: {info.Cpu.GetFormattedClockSpeed()}");
                content.AppendLine($"Mimari: {info.Cpu.Architecture}");
                content.AppendLine();
            }

            // GPU Information
            if (info.Gpus.Any())
            {
                content.AppendLine("--- EKRAN KARTI (GPU) ---");
                for (int i = 0; i < info.Gpus.Count; i++)
                {
                    var gpu = info.Gpus[i];
                    content.AppendLine($"GPU {i + 1}:");
                    content.AppendLine($"  Ad: {gpu.Name}");
                    content.AppendLine($"  Üretici: {gpu.Manufacturer}");
                    content.AppendLine($"  Model: {gpu.Model}");
                    content.AppendLine($"  Bellek: {gpu.GetFormattedMemorySize()}");
                    content.AppendLine($"  Sürücü Sürümü: {gpu.DriverVersion}");
                    content.AppendLine($"  Tür: {gpu.AdapterType}");
                }
                content.AppendLine();
            }

            // RAM Information
            if (info.Ram != null)
            {
                content.AppendLine("--- BELLEK (RAM) ---");
                content.AppendLine($"Toplam Bellek: {info.Ram.GetFormattedTotalMemory()}");
                content.AppendLine($"Kullanılabilir Bellek: {info.Ram.GetFormattedAvailableMemory()}");
                content.AppendLine($"Kullanım Oranı: {info.Ram.GetUsagePercentage():F1}%");
                
                if (info.Ram.Modules.Any())
                {
                    content.AppendLine("RAM Modülleri:");
                    foreach (var module in info.Ram.Modules)
                    {
                        content.AppendLine($"  - {module.GetDisplayName()}");
                        if (!string.IsNullOrWhiteSpace(module.BankLabel))
                            content.AppendLine($"    Slot: {module.BankLabel}");
                        if (!string.IsNullOrWhiteSpace(module.MemoryType))
                            content.AppendLine($"    Tür: {module.MemoryType}");
                    }
                }
                content.AppendLine();
            }

            // Motherboard Information
            if (info.Motherboard != null)
            {
                content.AppendLine("--- ANAKART ---");
                content.AppendLine($"Üretici: {info.Motherboard.Manufacturer}");
                content.AppendLine($"Model: {info.Motherboard.Model}");
                content.AppendLine($"Seri No: {info.Motherboard.SerialNumber}");
                content.AppendLine($"BIOS Üreticisi: {info.Motherboard.BiosManufacturer}");
                content.AppendLine($"BIOS Sürümü: {info.Motherboard.BiosVersion}");
                content.AppendLine();
            }

            // Storage Information
            if (info.StorageDevices.Any())
            {
                content.AppendLine("--- DEPOLAMA CİHAZLARI ---");
                foreach (var storage in info.StorageDevices)
                {
                    content.AppendLine($"Cihaz: {storage.GetDisplayName()}");
                    content.AppendLine($"  Üretici: {storage.Manufacturer}");
                    content.AppendLine($"  Boyut: {storage.GetFormattedSize()}");
                    content.AppendLine($"  Tür: {storage.MediaType}");
                    content.AppendLine($"  Arayüz: {storage.InterfaceType}");
                    content.AppendLine($"  Sağlık Durumu: {storage.HealthStatus}");
                    content.AppendLine();
                }
            }

            // PSU Information
            if (info.Psu != null)
            {
                content.AppendLine("--- GÜÇ KAYNAĞI (PSU) ---");
                content.AppendLine($"Ad: {info.Psu.GetDisplayName()}");
                content.AppendLine($"Üretici: {info.Psu.Manufacturer}");
                content.AppendLine($"Model: {info.Psu.Model}");
                content.AppendLine($"Güç: {info.Psu.GetFormattedWattage()}");
                content.AppendLine($"Tespit Durumu: {(info.Psu.IsDetected ? "Tespit Edildi" : "Tespit Edilemedi")}");
                content.AppendLine();
            }

            content.AppendLine("=== RAPOR SONU ===");
            
            return content.ToString();
        }
    }
}