using System.Threading.Channels;
using SerialPortASCIIDeviceController.Configuration;

namespace SerialPortASCIIDeviceController.Transport;

public sealed class MockSerialTransport : IDeviceTransport
{
    private readonly MockTransportConfiguration _config;
    private readonly int _responseDelayMs;
    private readonly Channel<string> _writeQueue = Channel.CreateUnbounded<string>();
    private readonly CancellationTokenSource _disposeTokenSource = new();
    private Task? _worker;

    public MockSerialTransport(string deviceName, MockTransportConfiguration config, int responseDelayMs)
    {
        DeviceName = deviceName;
        _config = config;
        _responseDelayMs = Math.Max(1, responseDelayMs);
    }

    public string DeviceName { get; }
    public DeviceConnectionState State { get; private set; } = DeviceConnectionState.Closed;
    public event EventHandler<DeviceMessage>? MessageReceived;
    public event EventHandler<DeviceConnectionState>? ConnectionStateChanged;

    public Task OpenAsync(CancellationToken cancellationToken = default)
    {
        if (State == DeviceConnectionState.Open)
        {
            return Task.CompletedTask;
        }

        SetState(DeviceConnectionState.Opening);
        _worker = Task.Run(() => ProcessWritesAsync(_disposeTokenSource.Token), CancellationToken.None);
        SetState(DeviceConnectionState.Open);
        Publish($"Mock RS232 open on {_config.PortName}, {_config.BaudRate} baud, {_config.DataBits}{_config.Parity[0]}{_config.StopBits}");
        return Task.CompletedTask;
    }

    public async Task CloseAsync(CancellationToken cancellationToken = default)
    {
        if (State == DeviceConnectionState.Closed)
        {
            return;
        }

        SetState(DeviceConnectionState.Closing);
        _writeQueue.Writer.TryComplete();
        await _disposeTokenSource.CancelAsync();

        if (_worker is not null)
        {
            try
            {
                await _worker.WaitAsync(TimeSpan.FromSeconds(1), cancellationToken);
            }
            catch (OperationCanceledException)
            {
            }
            catch (TimeoutException)
            {
            }
        }

        SetState(DeviceConnectionState.Closed);
    }

    public async Task WriteAsync(string payload, CancellationToken cancellationToken = default)
    {
        if (State != DeviceConnectionState.Open)
        {
            throw new InvalidOperationException($"Transport for '{DeviceName}' is not open.");
        }

        await _writeQueue.Writer.WriteAsync(payload, cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await CloseAsync();
        _disposeTokenSource.Dispose();
    }

    private async Task ProcessWritesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var payload in _writeQueue.Reader.ReadAllAsync(cancellationToken))
            {
                await Task.Delay(_responseDelayMs, cancellationToken);
                Publish($"RX ACK {payload}");
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void SetState(DeviceConnectionState state)
    {
        State = state;
        ConnectionStateChanged?.Invoke(this, state);
    }

    private void Publish(string text, DeviceMessageSeverity severity = DeviceMessageSeverity.Info)
    {
        MessageReceived?.Invoke(this, new DeviceMessage(DeviceName, text, DateTimeOffset.Now, severity));
    }
}
