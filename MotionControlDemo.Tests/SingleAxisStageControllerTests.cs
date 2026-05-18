using SerialPortASCIIDeviceController.Configuration;
using SerialPortASCIIDeviceController.Motion;
using SerialPortASCIIDeviceController.Transport;

namespace MotionControlDemo.Tests;

public sealed class SingleAxisStageControllerTests
{
    [Fact]
    public async Task ExecuteAsync_WhenMoveBeforeHome_RejectsMove()
    {
        await using var stage = await TestStageFactory.CreateOpenStageAsync();

        var result = await stage.ExecuteAsync(new MotionCommand("Device001", MotionCommandType.MoveAbsolute, 5, "MOVEABS 5"));

        Assert.False(result.Success);
        Assert.Equal(StageState.Idle, stage.Status.State);
    }

    [Fact]
    public async Task ExecuteAsync_WhenHomeCompletes_ReturnsIdleAndHomed()
    {
        await using var stage = await TestStageFactory.CreateOpenStageAsync();

        var result = await stage.ExecuteAsync(new MotionCommand("Device001", MotionCommandType.Home, null, "HOME"));

        Assert.True(result.Success, result.Message);
        await TestStageFactory.WaitForIdleAsync(stage);
        Assert.True(stage.Status.IsHomed);
        Assert.Equal(0, stage.Status.CurrentPosition, precision: 3);
    }

    [Fact]
    public async Task ExecuteAsync_WithAbsoluteAndRelativeMoves_UpdatesPosition()
    {
        await using var stage = await TestStageFactory.CreateOpenStageAsync();
        await stage.ExecuteAsync(new MotionCommand("Device001", MotionCommandType.Home, null, "HOME"));
        await TestStageFactory.WaitForIdleAsync(stage);

        await stage.ExecuteAsync(new MotionCommand("Device001", MotionCommandType.MoveAbsolute, 25, "MOVEABS 25"));
        await TestStageFactory.WaitForIdleAsync(stage);
        await stage.ExecuteAsync(new MotionCommand("Device001", MotionCommandType.MoveRelative, -5, "MOVEREL -5"));
        await TestStageFactory.WaitForIdleAsync(stage);

        Assert.Equal(20, stage.Status.CurrentPosition, precision: 3);
    }

    [Fact]
    public async Task ExecuteAsync_WhenMoveExceedsLimits_FaultsUntilReset()
    {
        await using var stage = await TestStageFactory.CreateOpenStageAsync();
        await stage.ExecuteAsync(new MotionCommand("Device001", MotionCommandType.Home, null, "HOME"));
        await TestStageFactory.WaitForIdleAsync(stage);

        var fault = await stage.ExecuteAsync(new MotionCommand("Device001", MotionCommandType.MoveAbsolute, 500, "MOVEABS 500"));

        Assert.False(fault.Success);
        Assert.Equal(StageState.Faulted, stage.Status.State);

        var reset = await stage.ExecuteAsync(new MotionCommand("Device001", MotionCommandType.Reset, null, "RESET"));

        Assert.True(reset.Success, reset.Message);
        Assert.Equal(StageState.Idle, stage.Status.State);
        Assert.Null(stage.Status.LastFault);
    }

    [Fact]
    public async Task ExecuteAsync_WhenStopDuringMotion_CancelsActiveMotion()
    {
        var config = new StageConfiguration
        {
            MinPosition = -10,
            MaxPosition = 100,
            HomePosition = 0,
            DefaultVelocity = 5,
            SimulatedResponseDelayMs = 5
        };
        var transport = new MockSerialTransport("Device001", new MockTransportConfiguration(), 1);
        await using var stage = new SingleAxisStageController("Device001", config, transport);
        await stage.OpenAsync();
        await stage.ExecuteAsync(new MotionCommand("Device001", MotionCommandType.Home, null, "HOME"));
        await TestStageFactory.WaitForIdleAsync(stage);

        await stage.ExecuteAsync(new MotionCommand("Device001", MotionCommandType.MoveAbsolute, 50, "MOVEABS 50"));
        await Task.Delay(50);
        var stop = await stage.ExecuteAsync(new MotionCommand("Device001", MotionCommandType.Stop, null, "STOP"));

        Assert.True(stop.Success, stop.Message);
        await TestStageFactory.WaitForIdleAsync(stage);
        Assert.True(stage.Status.CurrentPosition < 50);
    }
}
