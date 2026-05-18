using SerialPortASCIIDeviceController.Configuration;
using SerialPortASCIIDeviceController.Transport;

namespace MotionControlDemo.Tests;

public sealed class MockSerialTransportTests
{
    [Fact]
    public async Task WriteAsync_WhenOpen_EmitsTimestampedMessageAndCloses()
    {
        var transport = new MockSerialTransport("Device001", new MockTransportConfiguration(), 1);
        var messages = new List<DeviceMessage>();
        transport.MessageReceived += (_, message) => messages.Add(message);

        await transport.OpenAsync();
        await transport.WriteAsync("STATUS");
        await Task.Delay(50);
        await transport.CloseAsync();

        Assert.Contains(messages, message => message.DeviceName == "Device001" && message.Timestamp != default);
        Assert.Equal(DeviceConnectionState.Closed, transport.State);
    }
}
