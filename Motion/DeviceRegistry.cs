using SerialPortASCIIDeviceController.Configuration;
using SerialPortASCIIDeviceController.Transport;

namespace SerialPortASCIIDeviceController.Motion;

public sealed class DeviceRegistry : IAsyncDisposable
{
    private readonly Dictionary<string, SingleAxisStageController> _devices;

    private DeviceRegistry(Dictionary<string, SingleAxisStageController> devices)
    {
        _devices = devices;
        foreach (var device in _devices.Values)
        {
            device.MessageReceived += OnDeviceMessageReceived;
        }
    }

    public IReadOnlyDictionary<string, SingleAxisStageController> Devices => _devices;
    public event EventHandler<DeviceMessage>? MessageReceived;

    public static DeviceRegistry FromConfiguration(IReadOnlyDictionary<string, DeviceConfiguration> configuration)
    {
        var devices = new Dictionary<string, SingleAxisStageController>(StringComparer.OrdinalIgnoreCase);

        foreach (var (name, config) in configuration)
        {
            var transport = new MockSerialTransport(name, config.MockTransport, config.Stage.SimulatedResponseDelayMs);
            devices.Add(name, new SingleAxisStageController(name, config.Stage, transport));
        }

        return new DeviceRegistry(devices);
    }

    public async Task OpenAllAsync(CancellationToken cancellationToken = default)
    {
        foreach (var device in _devices.Values)
        {
            await device.OpenAsync(cancellationToken);
        }
    }

    public bool TryGetDevice(string name, out SingleAxisStageController? device)
    {
        return _devices.TryGetValue(name, out device);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var device in _devices.Values)
        {
            device.MessageReceived -= OnDeviceMessageReceived;
            await device.DisposeAsync();
        }
    }

    private void OnDeviceMessageReceived(object? sender, DeviceMessage message)
    {
        MessageReceived?.Invoke(this, message);
    }
}
