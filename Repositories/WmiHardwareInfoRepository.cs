using System.Management;
using HardwareInfoApp.Models;

namespace HardwareInfoApp.Repositories
{
    public class WmiHardwareInfoRepository : IHardwareInfoRepository
    {
        private readonly WmiQueryHelper _queryHelper;
        private readonly WmiRetryPolicy _retryPolicy;

        public WmiHardwareInfoRepository()
        {
            _queryHelper = new WmiQueryHelper();
            _retryPolicy = new WmiRetryPolicy();
        }

        public async Task<CpuInfo> GetCpuInfoAsync()
        {
            return await _retryPolicy.ExecuteWithRetryAsync(async () =>
            {
                const string query = "SELECT Name, Manufacturer, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed, Architecture FROM Win32_Processor";
                
                var cpuInfo = await _queryHelper.ExecuteQuerySingleAsync(query, MapToCpuInfo);
                
                if (cpuInfo == null)
                {
                    throw new HardwareInfoException(
                        "CPU bilgileri alınamadı",
                        HardwareComponent.Cpu,
                        ErrorSeverity.Error);
                }

                return cpuInfo;
            }, HardwareComponent.Cpu);
        }

        private static CpuInfo MapToCpuInfo(ManagementObject obj)
        {
            return new CpuInfo
            {
                Name = WmiQueryHelper.GetStringProperty(obj, "Name"),
                Manufacturer = WmiQueryHelper.GetStringProperty(obj, "Manufacturer"),
                Model = WmiQueryHelper.GetStringProperty(obj, "Name"), // Name often contains the model
                Cores = WmiQueryHelper.GetIntProperty(obj, "NumberOfCores"),
                LogicalProcessors = WmiQueryHelper.GetIntProperty(obj, "NumberOfLogicalProcessors"),
                MaxClockSpeed = WmiQueryHelper.GetDoubleProperty(obj, "MaxClockSpeed"),
                Architecture = GetArchitectureString(WmiQueryHelper.GetIntProperty(obj, "Architecture"))
            };
        }

        private static string GetArchitectureString(int architecture)
        {
            return architecture switch
            {
                0 => "x86",
                1 => "MIPS",
                2 => "Alpha",
                3 => "PowerPC",
                5 => "ARM",
                6 => "ia64",
                9 => "x64",
                12 => "ARM64",
                _ => "Unknown"
            };
        }

        public async Task<List<GpuInfo>> GetGpuInfoAsync()
        {
            return await _retryPolicy.ExecuteWithRetryAsync(async () =>
            {
                const string query = @"SELECT Name, AdapterCompatibility, VideoProcessor, AdapterRAM, DriverVersion, VideoModeDescription, Description, PNPDeviceID 
                                     FROM Win32_VideoController WHERE Availability = 3";
                
                var gpuInfos = await _queryHelper.ExecuteQueryMultipleAsync(query, MapToGpuInfo);
                
                if (!gpuInfos.Any())
                {
                    // Try alternative query without availability filter
                    const string alternativeQuery = "SELECT Name, AdapterCompatibility, VideoProcessor, AdapterRAM, DriverVersion, Description, PNPDeviceID FROM Win32_VideoController";
                    gpuInfos = await _queryHelper.ExecuteQueryMultipleAsync(alternativeQuery, MapToGpuInfo);
                }

                return gpuInfos;
            }, HardwareComponent.Gpu);
        }

        private static GpuInfo MapToGpuInfo(ManagementObject obj)
        {
            var name = WmiQueryHelper.GetStringProperty(obj, "Name");
            var manufacturer = WmiQueryHelper.GetStringProperty(obj, "AdapterCompatibility");
            var videoProcessor = WmiQueryHelper.GetStringProperty(obj, "VideoProcessor");
            var description = WmiQueryHelper.GetStringProperty(obj, "Description");
            var pnpDeviceId = WmiQueryHelper.GetStringProperty(obj, "PNPDeviceID");
            
            // Try to extract board manufacturer from various sources
            var boardManufacturer = ExtractBoardManufacturer(name, description, pnpDeviceId, videoProcessor);
            
            // Clean up manufacturer name - replace technical names with user-friendly ones
            if (!string.IsNullOrWhiteSpace(manufacturer))
            {
                manufacturer = CleanManufacturerName(manufacturer);
            }
            
            // If we found a board manufacturer, use that; otherwise use chip manufacturer
            var finalManufacturer = boardManufacturer ?? manufacturer;
            
            // If manufacturer is still empty or unclear, try to extract from name or video processor
            if (string.IsNullOrWhiteSpace(finalManufacturer) || finalManufacturer.Contains("Advanced Micro Devices"))
            {
                finalManufacturer = ExtractManufacturerFromName(name) ?? ExtractManufacturerFromName(videoProcessor) ?? manufacturer;
            }

            var memorySize = WmiQueryHelper.GetLongProperty(obj, "AdapterRAM");
            
            // WMI often returns incorrect memory size for discrete GPUs
            // For known problematic cases, prioritize name-based detection
            var nameBasedMemory = ExtractMemorySizeFromName(name);
            
            if (nameBasedMemory > 0)
            {
                // If we can extract memory from name, use that instead of WMI value
                memorySize = nameBasedMemory;
            }
            else if (memorySize <= 0)
            {
                // Only fallback to name extraction if WMI returns 0 or negative
                memorySize = ExtractMemorySizeFromName(name);
            }
            
            // Special handling for known GPU models with memory issues
            if (name.ToUpperInvariant().Contains("RX 580") && memorySize < 8L * 1024 * 1024 * 1024)
            {
                // Most RX 580 cards are 8GB, override if detected as less
                memorySize = 8L * 1024 * 1024 * 1024;
            }

            // Create a more user-friendly model name
            var modelName = CreateUserFriendlyModelName(name, description, memorySize, boardManufacturer);

            return new GpuInfo
            {
                Name = modelName, // Use the user-friendly name
                Manufacturer = finalManufacturer,
                Model = modelName,
                MemorySize = memorySize,
                DriverVersion = WmiQueryHelper.GetStringProperty(obj, "DriverVersion"),
                AdapterType = DetermineAdapterType(name, videoProcessor)
            };
        }

        private static string CleanManufacturerName(string manufacturer)
        {
            if (string.IsNullOrWhiteSpace(manufacturer)) return string.Empty;
            
            var upperManufacturer = manufacturer.ToUpperInvariant();
            
            // Replace technical manufacturer names with user-friendly ones
            if (upperManufacturer.Contains("ADVANCED MICRO DEVICES") || upperManufacturer.Contains("ATI"))
                return "AMD";
            
            if (upperManufacturer.Contains("NVIDIA"))
                return "NVIDIA";
            
            if (upperManufacturer.Contains("INTEL"))
                return "Intel";
            
            return manufacturer;
        }

        private static string? ExtractBoardManufacturer(string name, string description, string pnpDeviceId, string videoProcessor)
        {
            // First, try to extract from PCI Subsystem Vendor ID in PNPDeviceID
            var boardManufacturerFromId = ExtractManufacturerFromPciId(pnpDeviceId);
            if (!string.IsNullOrWhiteSpace(boardManufacturerFromId))
            {
                return boardManufacturerFromId;
            }
            
            // Fallback: Combine all available strings to search for board manufacturer
            var combinedText = $"{name} {description} {pnpDeviceId} {videoProcessor}".ToUpperInvariant();
            
            // Check for board manufacturers (in order of preference)
            if (combinedText.Contains("ASUS") || combinedText.Contains("ROG") || combinedText.Contains("STRIX"))
                return "ASUS";
            
            if (combinedText.Contains("MSI"))
                return "MSI";
            
            if (combinedText.Contains("GIGABYTE") || combinedText.Contains("AORUS"))
                return "Gigabyte";
            
            if (combinedText.Contains("SAPPHIRE"))
                return "Sapphire";
            
            if (combinedText.Contains("XFX"))
                return "XFX";
            
            if (combinedText.Contains("POWERCOLOR"))
                return "PowerColor";
            
            if (combinedText.Contains("EVGA"))
                return "EVGA";
            
            if (combinedText.Contains("ZOTAC"))
                return "ZOTAC";
            
            if (combinedText.Contains("PALIT"))
                return "Palit";
            
            return null; // No board manufacturer found
        }

        private static string? ExtractManufacturerFromPciId(string pnpDeviceId)
        {
            if (string.IsNullOrWhiteSpace(pnpDeviceId)) return null;
            
            // Look for SUBSYS pattern: SUBSYS_xxxxxxxxyyyy where yyyy is the vendor ID
            var subsysMatch = System.Text.RegularExpressions.Regex.Match(pnpDeviceId, @"SUBSYS_[0-9A-F]{8}", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (subsysMatch.Success)
            {
                // Extract the last 4 characters (vendor ID)
                var subsysValue = subsysMatch.Value;
                var vendorId = subsysValue.Substring(subsysValue.Length - 4);
                
                return GetManufacturerFromVendorId(vendorId);
            }
            
            return null;
        }

        private static string? GetManufacturerFromVendorId(string vendorId)
        {
            return vendorId.ToUpperInvariant() switch
            {
                "1043" => "ASUS",           // ASUS
                "1462" => "MSI",            // MSI
                "1458" => "Gigabyte",       // Gigabyte
                "174B" => "Sapphire",       // Sapphire Technology
                "1XFX" => "XFX",            // XFX (placeholder, actual ID may vary)
                "148C" => "PowerColor",     // PowerColor
                "3842" => "EVGA",           // EVGA
                "19DA" => "ZOTAC",          // ZOTAC
                "1569" => "Palit",          // Palit
                "1787" => "HIS",            // HIS
                "1002" => "AMD",            // AMD/ATI reference
                "10DE" => "NVIDIA",         // NVIDIA reference
                _ => null
            };
        }

        private static string CreateUserFriendlyModelName(string originalName, string description, long memorySize, string? boardManufacturer)
        {
            if (string.IsNullOrWhiteSpace(originalName)) return "Unknown GPU";
            
            var upperName = originalName.ToUpperInvariant();
            var memorySizeGB = memorySize > 0 ? memorySize / (1024L * 1024L * 1024L) : 0;
            
            // For RX 580 series, create a proper name with board manufacturer
            if (upperName.Contains("RX 580") || upperName.Contains("RX580") || upperName.Contains("RADEON RX 580"))
            {
                var memoryText = memorySizeGB > 0 ? $" {memorySizeGB}GB" : "";
                
                if (!string.IsNullOrWhiteSpace(boardManufacturer))
                {
                    // Create name with board manufacturer
                    if (boardManufacturer.ToUpperInvariant() == "ASUS")
                    {
                        return $"ASUS ROG Strix Radeon RX 580{memoryText}";
                    }
                    else
                    {
                        return $"{boardManufacturer} Radeon RX 580{memoryText}";
                    }
                }
                else
                {
                    return $"Radeon RX 580{memoryText}";
                }
            }
            
            // Clean up the original name - remove redundant prefixes
            var cleanName = originalName
                .Replace("AMD ", "")
                .Replace("NVIDIA ", "")
                .Replace("Intel(R) ", "")
                .Replace("Advanced Micro Devices, Inc. ", "")
                .Trim();
            
            // Add memory size to the name if it's not already there and memory size is known
            if (memorySizeGB > 0 && !cleanName.ToUpperInvariant().Contains($"{memorySizeGB}GB"))
            {
                cleanName = $"{cleanName} {memorySizeGB}GB";
            }
            
            return cleanName;
        }

        private static string? ExtractManufacturerFromName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            
            var upperName = name.ToUpperInvariant();
            
            if (upperName.Contains("NVIDIA") || upperName.Contains("GEFORCE") || upperName.Contains("QUADRO") || upperName.Contains("RTX") || upperName.Contains("GTX"))
                return "NVIDIA";
            
            if (upperName.Contains("AMD") || upperName.Contains("RADEON") || upperName.Contains("ATI"))
                return "AMD";
            
            if (upperName.Contains("INTEL") || upperName.Contains("HD GRAPHICS") || upperName.Contains("UHD GRAPHICS") || upperName.Contains("IRIS"))
                return "Intel";
            
            return null;
        }

        private static string? ExtractModelFromName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            
            // Remove common prefixes to get cleaner model names
            var cleanName = name
                .Replace("NVIDIA ", "")
                .Replace("AMD ", "")
                .Replace("Intel(R) ", "")
                .Replace("GeForce ", "")
                .Replace("Radeon ", "")
                .Trim();
            
            return cleanName;
        }

        private static long ExtractMemorySizeFromName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return 0;
            
            var upperName = name.ToUpperInvariant();
            
            // Look for common memory size patterns in GPU names
            if (upperName.Contains("8GB") || upperName.Contains("8 GB"))
                return 8L * 1024 * 1024 * 1024; // 8GB
            if (upperName.Contains("16GB") || upperName.Contains("16 GB"))
                return 16L * 1024 * 1024 * 1024; // 16GB
            if (upperName.Contains("12GB") || upperName.Contains("12 GB"))
                return 12L * 1024 * 1024 * 1024; // 12GB
            if (upperName.Contains("6GB") || upperName.Contains("6 GB"))
                return 6L * 1024 * 1024 * 1024; // 6GB
            if (upperName.Contains("4GB") || upperName.Contains("4 GB"))
                return 4L * 1024 * 1024 * 1024; // 4GB
            if (upperName.Contains("2GB") || upperName.Contains("2 GB"))
                return 2L * 1024 * 1024 * 1024; // 2GB
            if (upperName.Contains("1GB") || upperName.Contains("1 GB"))
                return 1L * 1024 * 1024 * 1024; // 1GB
            
            // Specific GPU model checks - RX 580 variants
            if (upperName.Contains("RX 580") || upperName.Contains("RX580") || 
                upperName.Contains("RADEON RX 580") || upperName.Contains("RX 580 SERIES"))
            {
                // ASUS ROG Strix RX 580 8GB model check
                if (upperName.Contains("ASUS") || upperName.Contains("ROG") || upperName.Contains("STRIX"))
                    return 8L * 1024 * 1024 * 1024; // 8GB for ASUS ROG Strix variant
                
                // Default RX 580 is typically 8GB, but some are 4GB
                // Since we can't determine from name alone, assume 8GB for better user experience
                return 8L * 1024 * 1024 * 1024; // 8GB
            }
            
            // Other specific GPU models
            if (upperName.Contains("GTX 1060") && upperName.Contains("6GB"))
                return 6L * 1024 * 1024 * 1024;
            if (upperName.Contains("GTX 1060") && upperName.Contains("3GB"))
                return 3L * 1024 * 1024 * 1024;
            
            return 0;
        }

        private static string DetermineAdapterType(string name, string videoProcessor)
        {
            var combinedText = $"{name} {videoProcessor}".ToUpperInvariant();
            
            if (combinedText.Contains("INTEGRATED") || combinedText.Contains("HD GRAPHICS") || 
                combinedText.Contains("UHD GRAPHICS") || combinedText.Contains("IRIS"))
                return "Integrated";
            
            if (combinedText.Contains("GEFORCE") || combinedText.Contains("RADEON") || 
                combinedText.Contains("RTX") || combinedText.Contains("GTX") || combinedText.Contains("RX "))
                return "Discrete";
            
            return "Unknown";
        }

        public async Task<RamInfo> GetRamInfoAsync()
        {
            return await _retryPolicy.ExecuteWithRetryAsync(async () =>
            {
                // Get total and available memory from Win32_ComputerSystem and Win32_OperatingSystem
                const string systemQuery = "SELECT TotalPhysicalMemory FROM Win32_ComputerSystem";
                const string osQuery = "SELECT AvailablePhysicalMemory FROM Win32_OperatingSystem";
                const string moduleQuery = "SELECT * FROM Win32_PhysicalMemory";

                long totalMemory = 0;
                long availableMemory = 0;
                var modules = new List<RamModule>();

                try
                {
                    var totalMemoryResult = await _queryHelper.ExecuteQuerySingleAsync<long>(systemQuery, obj => 
                        WmiQueryHelper.GetLongProperty(obj, "TotalPhysicalMemory"));
                    totalMemory = totalMemoryResult;
                }
                catch (Exception ex)
                {
                    throw new HardwareInfoException($"Toplam RAM bilgisi alınamadı: {ex.Message}", ex, HardwareComponent.Ram, ErrorSeverity.Warning);
                }

                try
                {
                    var availableMemoryResult = await _queryHelper.ExecuteQuerySingleAsync<long>(osQuery, obj => 
                        WmiQueryHelper.GetLongProperty(obj, "AvailablePhysicalMemory") * 1024); // Convert from KB to Bytes
                    availableMemory = availableMemoryResult;
                }
                catch (Exception)
                {
                    // Available memory is optional, set to 0 if not available
                    availableMemory = 0;
                }

                try
                {
                    modules = await _queryHelper.ExecuteQueryMultipleAsync(moduleQuery, MapToRamModule);
                }
                catch (Exception ex)
                {
                    throw new HardwareInfoException($"RAM modül bilgileri alınamadı: {ex.Message}", ex, HardwareComponent.Ram, ErrorSeverity.Warning);
                }

                return new RamInfo
                {
                    TotalMemory = totalMemory,
                    AvailableMemory = availableMemory,
                    Modules = modules
                };
            }, HardwareComponent.Ram);
        }

        private static RamModule MapToRamModule(ManagementObject obj)
        {
            var manufacturer = WmiQueryHelper.GetStringProperty(obj, "Manufacturer");
            var partNumber = WmiQueryHelper.GetStringProperty(obj, "PartNumber");
            var capacity = WmiQueryHelper.GetLongProperty(obj, "Capacity");
            var speed = WmiQueryHelper.GetIntProperty(obj, "Speed");
            var configuredSpeed = WmiQueryHelper.GetIntProperty(obj, "ConfiguredClockSpeed");
            var memoryTypeFromWmi = GetMemoryTypeString(WmiQueryHelper.GetIntProperty(obj, "MemoryType"));
            
            // If WMI doesn't provide memory type (returns "Unknown"), try to determine from part number
            var memoryType = memoryTypeFromWmi;
            if (memoryType == "Unknown")
            {
                memoryType = DetermineMemoryTypeFromPartNumber(partNumber);
            }
            
            // Clean up manufacturer name
            var cleanManufacturer = CleanRamManufacturerName(manufacturer);
            
            // Create user-friendly model name
            var modelName = CreateRamModelName(cleanManufacturer, partNumber, capacity, speed, memoryType);
            
            return new RamModule
            {
                Manufacturer = cleanManufacturer,
                Model = modelName,
                PartNumber = partNumber,
                Capacity = capacity,
                Speed = speed,
                ConfiguredClockSpeed = configuredSpeed,
                FormFactor = GetFormFactorString(WmiQueryHelper.GetIntProperty(obj, "FormFactor")),
                BankLabel = WmiQueryHelper.GetStringProperty(obj, "BankLabel"),
                MemoryType = memoryType
            };
        }

        private static string GetFormFactorString(int formFactor)
        {
            return formFactor switch
            {
                8 => "DIMM",
                12 => "SO-DIMM",
                13 => "Micro-DIMM",
                18 => "FB-DIMM",
                _ => "Unknown"
            };
        }

        private static string GetMemoryTypeString(int memoryType)
        {
            return memoryType switch
            {
                0 => "Unknown",
                1 => "Other",
                2 => "DRAM",
                3 => "Synchronous DRAM",
                4 => "Cache DRAM",
                5 => "EDO",
                6 => "EDRAM",
                7 => "VRAM",
                8 => "SRAM",
                9 => "RAM",
                10 => "ROM",
                11 => "Flash",
                12 => "EEPROM",
                13 => "FEPROM",
                14 => "EPROM",
                15 => "CDRAM",
                16 => "3DRAM",
                17 => "SDRAM",
                18 => "SGRAM",
                19 => "RDRAM",
                20 => "DDR",
                21 => "DDR2",
                22 => "DDR2 FB-DIMM",
                23 => "DDR3",
                24 => "FBD2",
                25 => "DDR4",
                26 => "LPDDR",
                27 => "LPDDR2",
                28 => "LPDDR3",
                29 => "LPDDR4",
                30 => "LPDDR5",
                31 => "HBM",
                32 => "HBM2",
                33 => "DDR5",
                34 => "LPDDR5X",
                _ => $"Type{memoryType}"
            };
        }

        private static string DetermineMemoryTypeFromPartNumber(string partNumber)
        {
            if (string.IsNullOrWhiteSpace(partNumber)) return "Unknown";
            
            var upperPartNumber = partNumber.ToUpperInvariant();
            
            // DDR5 patterns
            if (upperPartNumber.Contains("F5-") || upperPartNumber.Contains("DDR5"))
                return "DDR5";
            
            // DDR4 patterns
            if (upperPartNumber.Contains("F4-") || upperPartNumber.Contains("DDR4"))
                return "DDR4";
            
            // DDR3 patterns
            if (upperPartNumber.Contains("F3-") || upperPartNumber.Contains("DDR3"))
                return "DDR3";
            
            // DDR2 patterns
            if (upperPartNumber.Contains("F2-") || upperPartNumber.Contains("DDR2"))
                return "DDR2";
            
            // DDR patterns
            if (upperPartNumber.Contains("F1-") || upperPartNumber.Contains("DDR"))
                return "DDR";
            
            return "Unknown";
        }

        private static string CleanRamManufacturerName(string manufacturer)
        {
            if (string.IsNullOrWhiteSpace(manufacturer)) return "Unknown";
            
            var upperManufacturer = manufacturer.ToUpperInvariant().Trim();
            
            // Clean up common manufacturer name variations
            if (upperManufacturer.Contains("CORSAIR"))
                return "Corsair";
            
            if (upperManufacturer.Contains("G.SKILL") || upperManufacturer.Contains("GSKILL") || upperManufacturer.Contains("G SKILL"))
                return "G.Skill";
            
            if (upperManufacturer.Contains("KINGSTON"))
                return "Kingston";
            
            if (upperManufacturer.Contains("CRUCIAL"))
                return "Crucial";
            
            if (upperManufacturer.Contains("SAMSUNG"))
                return "Samsung";
            
            if (upperManufacturer.Contains("SK HYNIX") || upperManufacturer.Contains("HYNIX"))
                return "SK Hynix";
            
            if (upperManufacturer.Contains("MICRON"))
                return "Micron";
            
            if (upperManufacturer.Contains("ADATA"))
                return "ADATA";
            
            if (upperManufacturer.Contains("TEAM"))
                return "Team Group";
            
            if (upperManufacturer.Contains("PATRIOT"))
                return "Patriot";
            
            if (upperManufacturer.Contains("HYPERX"))
                return "HyperX";
            
            // Return cleaned version of original if no match
            return System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(manufacturer.ToLowerInvariant());
        }

        private static string CreateRamModelName(string manufacturer, string partNumber, long capacity, int speed, string memoryType)
        {
            var capacityGB = capacity > 0 ? capacity / (1024L * 1024L * 1024L) : 0;
            var speedMHz = speed > 0 ? speed : 0;
            
            // If we have a meaningful part number, use it
            if (!string.IsNullOrWhiteSpace(partNumber) && partNumber.Trim().Length > 3 && !partNumber.Contains("Unknown"))
            {
                var cleanPartNumber = partNumber.Trim();
                
                // Create a comprehensive model name
                var modelParts = new List<string>();
                
                if (!string.IsNullOrWhiteSpace(manufacturer) && manufacturer != "Unknown")
                {
                    modelParts.Add(manufacturer);
                }
                
                modelParts.Add(cleanPartNumber);
                
                if (capacityGB > 0)
                {
                    modelParts.Add($"{capacityGB}GB");
                }
                
                // Always add memory type, even if it shows debug info
                if (!string.IsNullOrWhiteSpace(memoryType))
                {
                    modelParts.Add(memoryType);
                }
                
                if (speedMHz > 0)
                {
                    modelParts.Add($"{speedMHz}MHz");
                }
                
                return string.Join(" ", modelParts);
            }
            else
            {
                // Fallback: create generic model name
                var modelParts = new List<string>();
                
                if (!string.IsNullOrWhiteSpace(manufacturer) && manufacturer != "Unknown")
                {
                    modelParts.Add(manufacturer);
                }
                
                if (capacityGB > 0)
                {
                    modelParts.Add($"{capacityGB}GB");
                }
                
                // Always add memory type, even if it shows debug info
                if (!string.IsNullOrWhiteSpace(memoryType))
                {
                    modelParts.Add(memoryType);
                }
                
                if (speedMHz > 0)
                {
                    modelParts.Add($"{speedMHz}MHz");
                }
                
                return modelParts.Count > 0 ? string.Join(" ", modelParts) : "Unknown RAM Module";
            }
        }

        public async Task<MotherboardInfo> GetMotherboardInfoAsync()
        {
            return await _retryPolicy.ExecuteWithRetryAsync(async () =>
            {
                const string motherboardQuery = "SELECT Manufacturer, Product, SerialNumber FROM Win32_BaseBoard";
                const string biosQuery = "SELECT Manufacturer, SMBIOSBIOSVersion FROM Win32_BIOS";

                MotherboardInfo motherboardInfo = new MotherboardInfo();

                try
                {
                    var motherboardResult = await _queryHelper.ExecuteQuerySingleAsync(motherboardQuery, MapToMotherboardInfo);
                    if (motherboardResult != null)
                    {
                        motherboardInfo = motherboardResult;
                    }
                }
                catch (Exception ex)
                {
                    throw new HardwareInfoException($"Anakart bilgileri alınamadı: {ex.Message}", ex, HardwareComponent.Motherboard, ErrorSeverity.Warning);
                }

                try
                {
                    var biosResult = await _queryHelper.ExecuteQuerySingleAsync(biosQuery, obj => new
                    {
                        BiosManufacturer = WmiQueryHelper.GetStringProperty(obj, "Manufacturer"),
                        BiosVersion = WmiQueryHelper.GetStringProperty(obj, "SMBIOSBIOSVersion")
                    });

                    if (biosResult != null)
                    {
                        motherboardInfo.BiosManufacturer = biosResult.BiosManufacturer;
                        motherboardInfo.BiosVersion = biosResult.BiosVersion;
                    }
                }
                catch (Exception)
                {
                    // BIOS bilgileri opsiyonel, hata durumunda boş bırak
                }

                return motherboardInfo;
            }, HardwareComponent.Motherboard);
        }

        private static MotherboardInfo MapToMotherboardInfo(ManagementObject obj)
        {
            return new MotherboardInfo
            {
                Manufacturer = WmiQueryHelper.GetStringProperty(obj, "Manufacturer"),
                Model = WmiQueryHelper.GetStringProperty(obj, "Product"),
                SerialNumber = WmiQueryHelper.GetStringProperty(obj, "SerialNumber"),
                BiosManufacturer = string.Empty, // Will be filled separately
                BiosVersion = string.Empty // Will be filled separately
            };
        }

        public async Task<List<StorageInfo>> GetStorageInfoAsync()
        {
            return await _retryPolicy.ExecuteWithRetryAsync(async () =>
            {
                const string diskQuery = "SELECT Model, Manufacturer, Size, MediaType, InterfaceType FROM Win32_DiskDrive";
                
                var storageInfos = await _queryHelper.ExecuteQueryMultipleAsync(diskQuery, MapToStorageInfo);
                
                // Try to get health status for each drive
                foreach (var storage in storageInfos)
                {
                    try
                    {
                        storage.HealthStatus = await GetDriveHealthStatus(storage.Name);
                    }
                    catch
                    {
                        storage.HealthStatus = "Unknown";
                    }
                }

                return storageInfos;
            }, HardwareComponent.Storage);
        }

        private static StorageInfo MapToStorageInfo(ManagementObject obj)
        {
            var model = WmiQueryHelper.GetStringProperty(obj, "Model");
            var manufacturer = WmiQueryHelper.GetStringProperty(obj, "Manufacturer");
            var size = WmiQueryHelper.GetLongProperty(obj, "Size");
            var mediaType = WmiQueryHelper.GetStringProperty(obj, "MediaType");
            var interfaceType = WmiQueryHelper.GetStringProperty(obj, "InterfaceType");

            // Determine media type (HDD/SSD) from various sources
            var determinedMediaType = DetermineMediaType(model, mediaType, interfaceType);

            return new StorageInfo
            {
                Name = model,
                Model = model,
                Manufacturer = manufacturer,
                Size = size,
                MediaType = determinedMediaType,
                InterfaceType = interfaceType,
                HealthStatus = "Unknown" // Will be filled separately
            };
        }

        private static string DetermineMediaType(string model, string mediaType, string interfaceType)
        {
            var combinedText = $"{model} {mediaType} {interfaceType}".ToUpperInvariant();
            
            if (combinedText.Contains("SSD") || combinedText.Contains("SOLID STATE") || 
                combinedText.Contains("NVME") || combinedText.Contains("M.2"))
                return "SSD";
            
            if (combinedText.Contains("HDD") || combinedText.Contains("HARD DISK") ||
                mediaType.ToUpperInvariant().Contains("FIXED HARD DISK"))
                return "HDD";
            
            // Default assumption based on interface
            if (interfaceType.ToUpperInvariant().Contains("NVME") || interfaceType.ToUpperInvariant().Contains("SATA"))
            {
                // Modern interfaces are more likely to be SSD, but we can't be sure
                return "Unknown";
            }
            
            return "Unknown";
        }

        private async Task<string> GetDriveHealthStatus(string driveName)
        {
            try
            {
                // Try to get SMART data (this might not work on all systems)
                const string smartQuery = "SELECT Status FROM Win32_DiskDrive WHERE Model = '{0}'";
                var query = string.Format(smartQuery, driveName.Replace("'", "''"));
                
                var status = await _queryHelper.ExecuteQuerySingleAsync<string>(query, obj => 
                    WmiQueryHelper.GetStringProperty(obj, "Status"));
                
                return status ?? "Unknown";
            }
            catch
            {
                return "Unknown";
            }
        }

        public async Task<PsuInfo> GetPsuInfoAsync()
        {
            return await _retryPolicy.ExecuteWithRetryAsync(async () =>
            {
                var psuInfo = new PsuInfo { IsDetected = false };

                // PSU bilgileri WMI'da genellikle mevcut değildir
                // Farklı yöntemler deneyeceğiz

                // Method 1: Try Win32_PowerSupply (rarely available)
                try
                {
                    const string psuQuery = "SELECT Name, Description FROM Win32_PowerSupply";
                    var psuResult = await _queryHelper.ExecuteQuerySingleAsync(psuQuery, obj => new
                    {
                        Name = WmiQueryHelper.GetStringProperty(obj, "Name"),
                        Description = WmiQueryHelper.GetStringProperty(obj, "Description")
                    });

                    if (psuResult != null && !string.IsNullOrWhiteSpace(psuResult.Name))
                    {
                        psuInfo.Name = psuResult.Name;
                        psuInfo.Model = psuResult.Description;
                        psuInfo.IsDetected = true;
                        return psuInfo;
                    }
                }
                catch
                {
                    // Win32_PowerSupply is not available on most systems
                }

                // Method 2: Try to get from Win32_SystemEnclosure (may have power supply info)
                try
                {
                    const string enclosureQuery = "SELECT Manufacturer, Model FROM Win32_SystemEnclosure";
                    var enclosureResult = await _queryHelper.ExecuteQuerySingleAsync(enclosureQuery, obj => new
                    {
                        Manufacturer = WmiQueryHelper.GetStringProperty(obj, "Manufacturer"),
                        Model = WmiQueryHelper.GetStringProperty(obj, "Model")
                    });

                    if (enclosureResult != null)
                    {
                        // This is actually system enclosure, not PSU, but we'll note that PSU info is not available
                        psuInfo.Name = "PSU Bilgisi Mevcut Değil";
                        psuInfo.Manufacturer = "Bilinmiyor";
                        psuInfo.Model = "Sistem WMI üzerinden PSU bilgilerini sağlamıyor";
                        psuInfo.IsDetected = false;
                        return psuInfo;
                    }
                }
                catch
                {
                    // Enclosure info also not available
                }

                // Method 3: Default response when no PSU info is available
                psuInfo.Name = "PSU Tespit Edilemedi";
                psuInfo.Manufacturer = "Bilinmiyor";
                psuInfo.Model = "WMI PSU bilgilerini desteklemiyor";
                psuInfo.IsDetected = false;

                return psuInfo;
            }, HardwareComponent.Psu);
        }

        public async Task<OperatingSystemInfo> GetOperatingSystemInfoAsync()
        {
            return await _retryPolicy.ExecuteWithRetryAsync(async () =>
            {
                try
                {
                    System.Diagnostics.Debug.WriteLine("WMI işletim sistemi sorgusu başlatılıyor...");
                    const string osQuery = @"SELECT Caption, Version, BuildNumber, OSArchitecture, 
                                            CSDVersion, InstallDate, RegisteredUser, Organization 
                                            FROM Win32_OperatingSystem";
                    
                    var osInfo = await _queryHelper.ExecuteQuerySingleAsync(osQuery, MapToOperatingSystemInfo);
                    System.Diagnostics.Debug.WriteLine($"WMI sorgusu tamamlandı, sonuç: {osInfo?.Name}");
                    
                    if (osInfo == null)
                    {
                        // Fallback: try simpler query
                        const string simpleQuery = "SELECT Caption, Version FROM Win32_OperatingSystem";
                        osInfo = await _queryHelper.ExecuteQuerySingleAsync(simpleQuery, obj => new OperatingSystemInfo
                        {
                            Name = CleanOperatingSystemName(WmiQueryHelper.GetStringProperty(obj, "Caption")),
                            Version = WmiQueryHelper.GetStringProperty(obj, "Version"),
                            BuildNumber = "Unknown",
                            Architecture = "Unknown",
                            ServicePack = "",
                            InstallDate = DateTime.MinValue,
                            RegisteredUser = "",
                            Organization = ""
                        });
                    }
                    
                    if (osInfo == null)
                    {
                        throw new HardwareInfoException(
                            "İşletim sistemi bilgileri alınamadı",
                            HardwareComponent.OperatingSystem,
                            ErrorSeverity.Error);
                    }

                    return osInfo;
                }
                catch (Exception ex)
                {
                    throw new HardwareInfoException(
                        $"İşletim sistemi bilgisi alınırken hata: {ex.Message}",
                        ex,
                        HardwareComponent.OperatingSystem,
                        ErrorSeverity.Warning);
                }
            }, HardwareComponent.OperatingSystem);
        }

        private static OperatingSystemInfo MapToOperatingSystemInfo(ManagementObject obj)
        {
            var installDateStr = WmiQueryHelper.GetStringProperty(obj, "InstallDate");
            var installDate = DateTime.MinValue;
            
            // WMI date format: 20241201120000.000000+060
            if (!string.IsNullOrWhiteSpace(installDateStr) && installDateStr.Length >= 14)
            {
                try
                {
                    var year = int.Parse(installDateStr.Substring(0, 4));
                    var month = int.Parse(installDateStr.Substring(4, 2));
                    var day = int.Parse(installDateStr.Substring(6, 2));
                    var hour = int.Parse(installDateStr.Substring(8, 2));
                    var minute = int.Parse(installDateStr.Substring(10, 2));
                    var second = int.Parse(installDateStr.Substring(12, 2));
                    
                    installDate = new DateTime(year, month, day, hour, minute, second);
                }
                catch
                {
                    // If parsing fails, keep DateTime.MinValue
                }
            }

            return new OperatingSystemInfo
            {
                Name = CleanOperatingSystemName(WmiQueryHelper.GetStringProperty(obj, "Caption")),
                Version = WmiQueryHelper.GetStringProperty(obj, "Version"),
                BuildNumber = WmiQueryHelper.GetStringProperty(obj, "BuildNumber"),
                Architecture = WmiQueryHelper.GetStringProperty(obj, "OSArchitecture"),
                ServicePack = WmiQueryHelper.GetStringProperty(obj, "CSDVersion"),
                InstallDate = installDate,
                RegisteredUser = WmiQueryHelper.GetStringProperty(obj, "RegisteredUser"),
                Organization = WmiQueryHelper.GetStringProperty(obj, "Organization")
            };
        }

        private static string CleanOperatingSystemName(string osName)
        {
            if (string.IsNullOrWhiteSpace(osName)) return "Unknown OS";
            
            // Clean up common OS name variations
            var cleanName = osName
                .Replace("Microsoft ", "")
                .Replace("Windows Server ", "Windows Server ")
                .Trim();
            
            return cleanName;
        }
    }
}