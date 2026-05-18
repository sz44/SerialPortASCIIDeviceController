using SerialPortASCIIDeviceController.Configuration;
using SerialPortASCIIDeviceController.ConsoleApp;
using SerialPortASCIIDeviceController.Motion;

namespace MotionControlDemo.Tests;

public sealed class CommandProcessorTests
{
    [Fact]
    public async Task ProcessAsync_RoutesCliSmokeScenario()
    {
        var configuration = new Dictionary<string, DeviceConfiguration>
        {
            ["Device001"] = new()
            {
                Id = "001",
                TransportType = "mock",
                Stage = new StageConfiguration
                {
                    MinPosition = -10,
                    MaxPosition = 100,
                    HomePosition = 0,
                    DefaultVelocity = 1000,
                    SimulatedResponseDelayMs = 5
                }
            }
        };

        await using var registry = DeviceRegistry.FromConfiguration(configuration);
        await registry.OpenAllAsync();
        var processor = new CommandProcessor(registry);

        var beforeHome = await processor.ProcessAsync("Device001 MOVEABS 10");
        Assert.Contains("must be homed", beforeHome.Message);

        await processor.ProcessAsync("Device001 HOME");
        await TestStageFactory.WaitForIdleAsync(registry.Devices["Device001"]);

        var move = await processor.ProcessAsync("Device001 MOVEABS 10");
        Assert.Contains("Accepted move", move.Message);

        await TestStageFactory.WaitForIdleAsync(registry.Devices["Device001"]);

        var status = await processor.ProcessAsync("Device001 STATUS");
        Assert.Contains("position=10", status.Message);
    }
}
