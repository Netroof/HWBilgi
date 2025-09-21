using HardwareInfoApp.Models;
using HardwareInfoApp.Services;
using System.Windows.Input;

namespace HardwareInfoApp.ViewModels
{
    public class MainViewModel : ViewModelBase
    {
        private readonly IHardwareInfoService _hardwareInfoService;
        private HardwareInfoModel? _hardwareInfo;
        private bool _isLoading;
        private string _statusMessage = "Hazır";
        private string _loadingProgress = "";
        private string _errorMessage = "";
        private bool _hasError;

        public MainViewModel(IHardwareInfoService hardwareInfoService)
        {
            _hardwareInfoService = hardwareInfoService ?? throw new ArgumentNullException(nameof(hardwareInfoService));
            
            RefreshCommand = new AsyncRelayCommand(RefreshAsync, () => !IsLoading);
            SaveCommand = new AsyncRelayCommand(SaveAsync, () => !IsLoading && HardwareInfo != null);
            
            // Load hardware info on startup
            _ = Task.Run(async () => await RefreshAsync());
        }

        public HardwareInfoModel? HardwareInfo
        {
            get => _hardwareInfo;
            private set => SetProperty(ref _hardwareInfo, value);
        }

        public bool IsLoading
        {
            get => _isLoading;
            private set => SetProperty(ref _isLoading, value);
        }

        public string StatusMessage
        {
            get => _statusMessage;
            private set => SetProperty(ref _statusMessage, value);
        }

        public string LoadingProgress
        {
            get => _loadingProgress;
            private set => SetProperty(ref _loadingProgress, value);
        }

        public string ErrorMessage
        {
            get => _errorMessage;
            private set => SetProperty(ref _errorMessage, value);
        }

        public bool HasError
        {
            get => _hasError;
            private set => SetProperty(ref _hasError, value);
        }

        public ICommand RefreshCommand { get; }
        public ICommand SaveCommand { get; }

        // Computed properties for UI binding
        public string CpuDisplayText => HardwareInfo?.Cpu != null 
            ? $"{HardwareInfo.Cpu.Name} ({HardwareInfo.Cpu.Cores} çekirdek, {HardwareInfo.Cpu.GetFormattedClockSpeed()})"
            : "CPU bilgisi mevcut değil";

        public string RamDisplayText => HardwareInfo?.Ram != null
            ? $"{HardwareInfo.Ram.GetFormattedTotalMemory()} (Kullanılabilir: {HardwareInfo.Ram.GetFormattedAvailableMemory()})"
            : "RAM bilgisi mevcut değil";

        public string GpuDisplayText => HardwareInfo?.Gpus?.FirstOrDefault() != null
            ? $"{HardwareInfo.Gpus.First().Name} ({HardwareInfo.Gpus.First().GetFormattedMemorySize()})"
            : "GPU bilgisi mevcut değil";

        public string MotherboardDisplayText => HardwareInfo?.Motherboard != null
            ? HardwareInfo.Motherboard.GetDisplayName()
            : "Anakart bilgisi mevcut değil";

        public string StorageDisplayText => HardwareInfo?.StorageDevices?.FirstOrDefault() != null
            ? $"{HardwareInfo.StorageDevices.First().GetDisplayName()} ({HardwareInfo.StorageDevices.First().GetFormattedSize()})"
            : "Depolama bilgisi mevcut değil";

        public string PsuDisplayText => HardwareInfo?.Psu != null
            ? $"{HardwareInfo.Psu.GetDisplayName()} ({HardwareInfo.Psu.GetFormattedWattage()})"
            : "PSU bilgisi mevcut değil";

        public string LastUpdatedText => HardwareInfo != null
            ? $"Son güncelleme: {HardwareInfo.LastUpdated:dd.MM.yyyy HH:mm:ss}"
            : "";

        private async Task RefreshAsync()
        {
            try
            {
                IsLoading = true;
                ClearError();
                StatusMessage = "Donanım bilgileri yükleniyor...";
                LoadingProgress = "";

                var progress = new Progress<string>(message =>
                {
                    LoadingProgress = message;
                });

                await _hardwareInfoService.RefreshHardwareInfoAsync(progress);
                HardwareInfo = await _hardwareInfoService.GetAllHardwareInfoAsync();

                StatusMessage = "Donanım bilgileri başarıyla yüklendi";
                LoadingProgress = "";

                // Notify UI of computed property changes
                OnPropertyChanged(nameof(CpuDisplayText));
                OnPropertyChanged(nameof(RamDisplayText));
                OnPropertyChanged(nameof(GpuDisplayText));
                OnPropertyChanged(nameof(MotherboardDisplayText));
                OnPropertyChanged(nameof(PsuDisplayText));
                OnPropertyChanged(nameof(OperatingSystemDisplayText));
                OnPropertyChanged(nameof(OperatingSystemInstallDate));
                OnPropertyChanged(nameof(LastUpdatedText));
            }
            catch (HardwareInfoException ex)
            {
                HandleError($"Donanım bilgisi hatası: {ex.Message}", ex.Severity);
                LoadingProgress = "";
            }
            catch (Exception ex)
            {
                HandleError($"Beklenmeyen hata: {ex.Message}", ErrorSeverity.Error);
                LoadingProgress = "";
            }
            finally
            {
                IsLoading = false;
            }
        }

        private async Task SaveAsync()
        {
            if (HardwareInfo == null)
                return;

            try
            {
                IsLoading = true;
                ClearError();
                StatusMessage = "Dosya kaydetme konumu seçiliyor...";

                // Show SaveFileDialog
                var fileName = $"DonanımBilgileri_{DateTime.Now:yyyyMMdd_HHmmss}.txt";
                var filePath = ShowSaveFileDialog(fileName);

                if (string.IsNullOrEmpty(filePath))
                {
                    StatusMessage = "Kaydetme işlemi iptal edildi";
                    return;
                }

                StatusMessage = "Dosya kaydediliyor...";
                var success = await _hardwareInfoService.SaveToFileAsync(HardwareInfo, filePath);

                if (success)
                {
                    StatusMessage = $"Dosya başarıyla kaydedildi: {System.IO.Path.GetFileName(filePath)}";
                }
                else
                {
                    HandleError("Dosya kaydetme başarısız", ErrorSeverity.Error);
                }
            }
            catch (HardwareInfoException ex)
            {
                HandleError($"Kaydetme hatası: {ex.Message}", ex.Severity);
            }
            catch (Exception ex)
            {
                HandleError($"Beklenmeyen kaydetme hatası: {ex.Message}", ErrorSeverity.Error);
            }
            finally
            {
                IsLoading = false;
            }
        }

        private string? ShowSaveFileDialog(string defaultFileName)
        {
            var saveFileDialog = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Donanım Bilgilerini Kaydet",
                FileName = defaultFileName,
                DefaultExt = ".txt",
                Filter = "Metin Dosyaları (*.txt)|*.txt|Tüm Dosyalar (*.*)|*.*",
                FilterIndex = 1,
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                AddExtension = true,
                CheckPathExists = true,
                OverwritePrompt = true
            };

            var result = saveFileDialog.ShowDialog();
            return result == true ? saveFileDialog.FileName : null;
        }

        public void ForceRefresh()
        {
            if (!IsLoading)
            {
                _ = Task.Run(async () => await RefreshAsync());
            }
        }

        public async Task SaveToSpecificPathAsync(string filePath)
        {
            if (HardwareInfo == null || string.IsNullOrWhiteSpace(filePath))
                return;

            try
            {
                IsLoading = true;
                ClearError();
                StatusMessage = "Dosya kaydediliyor...";

                var success = await _hardwareInfoService.SaveToFileAsync(HardwareInfo, filePath);

                if (success)
                {
                    StatusMessage = $"Dosya başarıyla kaydedildi: {System.IO.Path.GetFileName(filePath)}";
                }
                else
                {
                    HandleError("Dosya kaydetme başarısız", ErrorSeverity.Error);
                }
            }
            catch (HardwareInfoException ex)
            {
                HandleError($"Dosya kaydetme hatası: {ex.Message}", ex.Severity);
            }
            catch (Exception ex)
            {
                HandleError($"Beklenmeyen dosya hatası: {ex.Message}", ErrorSeverity.Error);
            }
            finally
            {
                IsLoading = false;
            }
        }

        public async Task SaveWithDialogAsync()
        {
            await SaveAsync();
        }

        private void HandleError(string message, ErrorSeverity severity)
        {
            ErrorMessage = message;
            HasError = true;
            
            StatusMessage = severity switch
            {
                ErrorSeverity.Warning => $"Uyarı: {message}",
                ErrorSeverity.Error => $"Hata: {message}",
                ErrorSeverity.Critical => $"Kritik Hata: {message}",
                _ => message
            };
        }

        private void ClearError()
        {
            ErrorMessage = "";
            HasError = false;
        }

        public void DismissError()
        {
            ClearError();
            StatusMessage = "Hazır";
        }

        // Operating System Display Properties
        public string OperatingSystemDisplayText => HardwareInfo?.OperatingSystem != null
            ? $"{HardwareInfo.OperatingSystem.Name} (Build {HardwareInfo.OperatingSystem.BuildNumber})"
            : $"{Environment.OSVersion.VersionString} ({Environment.OSVersion.Platform})";

        public string OperatingSystemInstallDate => HardwareInfo?.OperatingSystem != null && HardwareInfo.OperatingSystem.InstallDate != DateTime.MinValue
            ? $"Kurulum: {HardwareInfo.OperatingSystem.InstallDate:dd.MM.yyyy}"
            : $"Mimari: {(Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit")}";
    }
}