using SerialPortASCIIDeviceController.Configuration;
using SerialPortASCIIDeviceController.Motion;
using SerialPortASCIIDeviceController.Transport;

namespace MotionControlDemo.Tests;

internal static class TestStageFactory
{
    public static async Task<SingleAxisStageController> CreateOpenStageAsync()
    {
        var config = new StageConfiguration
        {
            MinPosition = -10,
            MaxPosition = 100,
            HomePosition = 0,
            DefaultVelocity = 1000,
            SimulatedResponseDelayMs = 5
        };
        var transport = new MockSerialTransport("Device001", new MockTransportConfiguration(), 1);
        var stage = new SingleAxisStageController("Device001", config, transport);
        await stage.OpenAsync();
        return stage;
    }

    public static async Task WaitForIdleAsync(SingleAxisStageController stage, int timeoutMs = 1000)
    {
        var deadline = DateTimeOffset.Now.AddMilliseconds(timeoutMs);
        while (DateTimeOffset.Now < deadline)
        {
            if (stage.Status.State == StageState.Idle)
            {
                return;
            }

            await Task.Delay(10);
        }

        throw new TimeoutException($"Stage did not become idle. Current status: {stage.Status}");
    }
}
