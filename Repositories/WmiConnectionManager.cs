using System.Management;
using HardwareInfoApp.Models;

namespace HardwareInfoApp.Repositories
{
    public class WmiConnectionManager : IDisposable
    {
        private readonly Dictionary<string, ManagementScope> _scopes;
        private readonly object _lock = new object();
        private bool _disposed = false;

        public WmiConnectionManager()
        {
            _scopes = new Dictionary<string, ManagementScope>();
        }

        public ManagementScope GetScope(string scopePath = "root\\cimv2")
        {
            lock (_lock)
            {
                if (_disposed)
                    throw new ObjectDisposedException(nameof(WmiConnectionManager));

                if (_scopes.TryGetValue(scopePath, out var existingScope))
                {
                    if (existingScope.IsConnected)
                        return existingScope;
                    
                    // Remove disconnected scope
                    _scopes.Remove(scopePath);
                }

                try
                {
                    var scope = new ManagementScope(scopePath);
                    scope.Connect();
                    _scopes[scopePath] = scope;
                    return scope;
                }
                catch (ManagementException ex)
                {
                    throw new HardwareInfoException(
                        $"WMI bağlantısı kurulamadı ({scopePath}): {ex.Message}",
                        ex,
                        HardwareComponent.Cpu, // Default component
                        ErrorSeverity.Critical);
                }
                catch (UnauthorizedAccessException ex)
                {
                    throw new HardwareInfoException(
                        $"WMI erişim reddedildi ({scopePath}): {ex.Message}",
                        ex,
                        HardwareComponent.Cpu, // Default component
                        ErrorSeverity.Critical);
                }
            }
        }

        public bool TestConnection(string scopePath = "root\\cimv2")
        {
            try
            {
                var testScope = new ManagementScope(scopePath);
                testScope.Connect();
                return testScope.IsConnected;
            }
            catch
            {
                return false;
            }
        }

        public void DisconnectAll()
        {
            lock (_lock)
            {
                // ManagementScope doesn't implement IDisposable, just clear the collection
                _scopes.Clear();
            }
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                DisconnectAll();
                _disposed = true;
            }
        }
    }
}