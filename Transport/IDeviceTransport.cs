namespace SerialPortASCIIDeviceController.Transport;

public interface IDeviceTransport : IAsyncDisposable
{
    string DeviceName { get; }
    DeviceConnectionState State { get; }
    event EventHandler<DeviceMessage>? MessageReceived;
    event EventHandler<DeviceConnectionState>? ConnectionStateChanged;
    Task OpenAsync(CancellationToken cancellationToken = default);
    Task CloseAsync(CancellationToken cancellationToken = default);
    Task WriteAsync(string payload, CancellationToken cancellationToken = default);
}
