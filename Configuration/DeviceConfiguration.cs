namespace SerialPortASCIIDeviceController.Configuration;

public sealed class DeviceConfiguration
{
    public required string Id { get; init; }
    public string? DisplayName { get; init; }
    public required string TransportType { get; init; }
    public required StageConfiguration Stage { get; init; }
    public MockTransportConfiguration MockTransport { get; init; } = new();
}

public sealed class StageConfiguration
{
    public double MinPosition { get; init; } = -100;
    public double MaxPosition { get; init; } = 100;
    public double HomePosition { get; init; } = 0;
    public double DefaultVelocity { get; init; } = 10;
    public int SimulatedResponseDelayMs { get; init; } = 250;
}

public sealed class MockTransportConfiguration
{
    public string PortName { get; init; } = "COM1";
    public int BaudRate { get; init; } = 9600;
    public string Parity { get; init; } = "None";
    public int DataBits { get; init; } = 8;
    public string StopBits { get; init; } = "One";
}
