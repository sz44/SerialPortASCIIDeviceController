namespace SerialPortASCIIDeviceController.Transport;

public enum DeviceMessageSeverity
{
    Info,
    Warning,
    Error
}

public sealed record DeviceMessage(
    string DeviceName,
    string Text,
    DateTimeOffset Timestamp,
    DeviceMessageSeverity Severity = DeviceMessageSeverity.Info);
