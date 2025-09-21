using HardwareInfoApp.Models;

namespace HardwareInfoApp.Repositories
{
    public class WmiRetryPolicy
    {
        private readonly int _maxRetries;
        private readonly TimeSpan _baseDelay;

        public WmiRetryPolicy(int maxRetries = 3, TimeSpan? baseDelay = null)
        {
            _maxRetries = maxRetries;
            _baseDelay = baseDelay ?? TimeSpan.FromMilliseconds(500);
        }

        public async Task<T> ExecuteWithRetryAsync<T>(Func<Task<T>> operation, HardwareComponent component)
        {
            Exception? lastException = null;
            
            for (int attempt = 0; attempt <= _maxRetries; attempt++)
            {
                try
                {
                    return await operation();
                }
                catch (HardwareInfoException ex) when (ex.Severity == ErrorSeverity.Critical)
                {
                    // Don't retry critical errors (like access denied)
                    throw;
                }
                catch (Exception ex)
                {
                    lastException = ex;
                    
                    if (attempt == _maxRetries)
                        break;

                    // Exponential backoff
                    var delay = TimeSpan.FromMilliseconds(_baseDelay.TotalMilliseconds * Math.Pow(2, attempt));
                    await Task.Delay(delay);
                }
            }

            // If we get here, all retries failed
            throw new HardwareInfoException(
                $"WMI işlemi {_maxRetries + 1} deneme sonrası başarısız oldu: {lastException?.Message}",
                lastException!,
                component,
                ErrorSeverity.Error);
        }

        public async Task ExecuteWithRetryAsync(Func<Task> operation, HardwareComponent component)
        {
            await ExecuteWithRetryAsync(async () =>
            {
                await operation();
                return true; // Dummy return value
            }, component);
        }
    }
}