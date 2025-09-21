using System.Management;
using HardwareInfoApp.Models;

namespace HardwareInfoApp.Repositories
{
    public class WmiQueryHelper
    {
        private readonly int _timeoutMs;

        public WmiQueryHelper(int timeoutMs = 30000)
        {
            _timeoutMs = timeoutMs;
        }

        public async Task<List<ManagementObject>> ExecuteQueryAsync(string query, string scope = "root\\cimv2")
        {
            return await Task.Run(() =>
            {
                var results = new List<ManagementObject>();
                
                try
                {
                    var managementScope = new ManagementScope(scope);
                    managementScope.Connect();

                    using var searcher = new ManagementObjectSearcher(managementScope, new ObjectQuery(query));
                    searcher.Options.Timeout = TimeSpan.FromMilliseconds(_timeoutMs);

                    using var collection = searcher.Get();
                    
                    foreach (ManagementObject obj in collection)
                    {
                        results.Add(obj);
                    }
                }
                catch (ManagementException ex)
                {
                    throw new HardwareInfoException(
                        $"WMI sorgusu başarısız: {ex.Message}", 
                        ex, 
                        HardwareComponent.Cpu, // Default component, will be overridden by caller
                        ErrorSeverity.Error);
                }
                catch (UnauthorizedAccessException ex)
                {
                    throw new HardwareInfoException(
                        $"WMI erişim reddedildi: {ex.Message}", 
                        ex, 
                        HardwareComponent.Cpu, // Default component, will be overridden by caller
                        ErrorSeverity.Critical);
                }
                catch (Exception ex)
                {
                    throw new HardwareInfoException(
                        $"WMI sorgusu sırasında beklenmeyen hata: {ex.Message}", 
                        ex, 
                        HardwareComponent.Cpu, // Default component, will be overridden by caller
                        ErrorSeverity.Error);
                }

                return results;
            });
        }

        public async Task<T?> ExecuteQuerySingleAsync<T>(string query, Func<ManagementObject, T> mapper, string scope = "root\\cimv2")
        {
            var results = await ExecuteQueryAsync(query, scope);
            var firstResult = results.FirstOrDefault();
            
            if (firstResult == null)
                return default;

            try
            {
                return mapper(firstResult);
            }
            finally
            {
                firstResult.Dispose();
            }
        }

        public async Task<List<T>> ExecuteQueryMultipleAsync<T>(string query, Func<ManagementObject, T> mapper, string scope = "root\\cimv2")
        {
            var results = await ExecuteQueryAsync(query, scope);
            var mappedResults = new List<T>();

            foreach (var result in results)
            {
                try
                {
                    var mapped = mapper(result);
                    if (mapped != null)
                        mappedResults.Add(mapped);
                }
                finally
                {
                    result.Dispose();
                }
            }

            return mappedResults;
        }

        public static string GetStringProperty(ManagementObject obj, string propertyName)
        {
            try
            {
                return obj[propertyName]?.ToString()?.Trim() ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        public static int GetIntProperty(ManagementObject obj, string propertyName, int defaultValue = 0)
        {
            try
            {
                var value = obj[propertyName];
                if (value == null) return defaultValue;
                
                if (int.TryParse(value.ToString(), out int result))
                    return result;
                
                return defaultValue;
            }
            catch
            {
                return defaultValue;
            }
        }

        public static long GetLongProperty(ManagementObject obj, string propertyName, long defaultValue = 0)
        {
            try
            {
                var value = obj[propertyName];
                if (value == null) return defaultValue;
                
                if (long.TryParse(value.ToString(), out long result))
                    return result;
                
                return defaultValue;
            }
            catch
            {
                return defaultValue;
            }
        }

        public static double GetDoubleProperty(ManagementObject obj, string propertyName, double defaultValue = 0.0)
        {
            try
            {
                var value = obj[propertyName];
                if (value == null) return defaultValue;
                
                if (double.TryParse(value.ToString(), out double result))
                    return result;
                
                return defaultValue;
            }
            catch
            {
                return defaultValue;
            }
        }

        public static uint GetUIntProperty(ManagementObject obj, string propertyName, uint defaultValue = 0)
        {
            try
            {
                var value = obj[propertyName];
                if (value == null) return defaultValue;
                
                if (uint.TryParse(value.ToString(), out uint result))
                    return result;
                
                return defaultValue;
            }
            catch
            {
                return defaultValue;
            }
        }
    }
}