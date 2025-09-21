namespace HardwareInfoApp.Models
{
    public class HardwareInfoException : Exception
    {
        public HardwareComponent Component { get; set; }
        public ErrorSeverity Severity { get; set; }

        public HardwareInfoException(string message, HardwareComponent component, ErrorSeverity severity) 
            : base(message)
        {
            Component = component;
            Severity = severity;
        }

        public HardwareInfoException(string message, Exception innerException, HardwareComponent component, ErrorSeverity severity) 
            : base(message, innerException)
        {
            Component = component;
            Severity = severity;
        }
    }
}