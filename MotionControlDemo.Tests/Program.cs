using SerialPortASCIIDeviceController.Configuration;
using SerialPortASCIIDeviceController.ConsoleApp;
using SerialPortASCIIDeviceController.Motion;
using SerialPortASCIIDeviceController.Transport;

var tests = new (string Name, Func<Task> Run)[]
{
    ("Parser accepts valid numeric command", ParserAcceptsValidNumericCommand),
    ("Parser rejects unknown command", ParserRejectsUnknownCommand),
    ("Parser rejects invalid numeric argument", ParserRejectsInvalidNumericArgument),
    ("Move before home is rejected", MoveBeforeHomeIsRejected),
    ("Home transitions stage to idle and homed", HomeTransitionsStageToIdleAndHomed),
    ("Absolute and relative moves update position", MovesUpdatePosition),
    ("Out-of-limit move faults and reset clears fault", OutOfLimitMoveFaultsAndResetClearsFault),
    ("Stop cancels active motion", StopCancelsActiveMotion),
    ("Mock transport emits timestamped messages and closes", MockTransportEmitsMessagesAndCloses),
    ("CLI smoke scenario routes commands", CliSmokeScenarioRoutesCommands)
};

var failed = 0;
foreach (var test in tests)
{
    try
    {
        await test.Run();
        Console.WriteLine($"PASS {test.Name}");
    }
    catch (Exception ex)
    {
        failed++;
        Console.WriteLine($"FAIL {test.Name}: {ex.Message}");
    }
}

if (failed > 0)
{
    Environment.ExitCode = 1;
    Console.WriteLine($"{failed} test(s) failed.");
}
else
{
    Console.WriteLine("All tests passed.");
}

static void Assert(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}

static async Task<SingleAxisStageController> CreateOpenStageAsync()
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

static async Task WaitForIdleAsync(SingleAxisStageController stage, int timeoutMs = 1000)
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

static Task ParserAcceptsValidNumericCommand()
{
    var parser = new MotionCommandParser();
    var result = parser.TryParse("Device001 MOVEABS 25.5", out var command);
    Assert(result.Success, result.Message);
    var parsedCommand = command ?? throw new InvalidOperationException("Expected command.");
    Assert(parsedCommand.Type == MotionCommandType.MoveAbsolute, "Expected MOVEABS.");
    Assert(parsedCommand.Value == 25.5, "Expected parsed value.");
    return Task.CompletedTask;
}

static Task ParserRejectsUnknownCommand()
{
    var parser = new MotionCommandParser();
    var result = parser.TryParse("Device001 JOG 5", out _);
    Assert(!result.Success, "Unknown command should fail.");
    Assert(result.Message.Contains("Unknown command"), "Expected useful error.");
    return Task.CompletedTask;
}

static Task ParserRejectsInvalidNumericArgument()
{
    var parser = new MotionCommandParser();
    var result = parser.TryParse("Device001 MOVEABS abc", out _);
    Assert(!result.Success, "Invalid number should fail.");
    Assert(result.Message.Contains("numeric"), "Expected numeric error.");
    return Task.CompletedTask;
}

static async Task MoveBeforeHomeIsRejected()
{
    await using var stage = await CreateOpenStageAsync();
    var result = await stage.ExecuteAsync(new MotionCommand("Device001", MotionCommandType.MoveAbsolute, 5, "MOVEABS 5"));
    Assert(!result.Success, "Move before home should fail.");
    Assert(stage.Status.State == StageState.Idle, "Rejected move should not change state.");
}

static async Task HomeTransitionsStageToIdleAndHomed()
{
    await using var stage = await CreateOpenStageAsync();
    var result = await stage.ExecuteAsync(new MotionCommand("Device001", MotionCommandType.Home, null, "HOME"));
    Assert(result.Success, result.Message);
    await WaitForIdleAsync(stage);
    Assert(stage.Status.IsHomed, "Stage should be homed.");
    Assert(Math.Abs(stage.Status.CurrentPosition) < 0.001, "Stage should home to zero.");
}

static async Task MovesUpdatePosition()
{
    await using var stage = await CreateOpenStageAsync();
    await stage.ExecuteAsync(new MotionCommand("Device001", MotionCommandType.Home, null, "HOME"));
    await WaitForIdleAsync(stage);
    await stage.ExecuteAsync(new MotionCommand("Device001", MotionCommandType.MoveAbsolute, 25, "MOVEABS 25"));
    await WaitForIdleAsync(stage);
    await stage.ExecuteAsync(new MotionCommand("Device001", MotionCommandType.MoveRelative, -5, "MOVEREL -5"));
    await WaitForIdleAsync(stage);
    Assert(Math.Abs(stage.Status.CurrentPosition - 20) < 0.001, $"Expected position 20, got {stage.Status.CurrentPosition}.");
}

static async Task OutOfLimitMoveFaultsAndResetClearsFault()
{
    await using var stage = await CreateOpenStageAsync();
    await stage.ExecuteAsync(new MotionCommand("Device001", MotionCommandType.Home, null, "HOME"));
    await WaitForIdleAsync(stage);
    var fault = await stage.ExecuteAsync(new MotionCommand("Device001", MotionCommandType.MoveAbsolute, 500, "MOVEABS 500"));
    Assert(!fault.Success, "Out-of-limit move should fail.");
    Assert(stage.Status.State == StageState.Faulted, "Out-of-limit move should fault.");
    var reset = await stage.ExecuteAsync(new MotionCommand("Device001", MotionCommandType.Reset, null, "RESET"));
    Assert(reset.Success, reset.Message);
    Assert(stage.Status.State == StageState.Idle, "Reset should return to idle.");
    Assert(stage.Status.LastFault is null, "Reset should clear fault.");
}

static async Task StopCancelsActiveMotion()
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
    await WaitForIdleAsync(stage);
    await stage.ExecuteAsync(new MotionCommand("Device001", MotionCommandType.MoveAbsolute, 50, "MOVEABS 50"));
    await Task.Delay(50);
    var stop = await stage.ExecuteAsync(new MotionCommand("Device001", MotionCommandType.Stop, null, "STOP"));
    Assert(stop.Success, stop.Message);
    await WaitForIdleAsync(stage);
    Assert(stage.Status.CurrentPosition < 50, "Stop should prevent completing the full move.");
}

static async Task MockTransportEmitsMessagesAndCloses()
{
    var transport = new MockSerialTransport("Device001", new MockTransportConfiguration(), 1);
    var messages = new List<DeviceMessage>();
    transport.MessageReceived += (_, message) => messages.Add(message);
    await transport.OpenAsync();
    await transport.WriteAsync("STATUS");
    await Task.Delay(50);
    await transport.CloseAsync();
    Assert(messages.Any(m => m.DeviceName == "Device001" && m.Timestamp != default), "Expected timestamped message.");
    Assert(transport.State == DeviceConnectionState.Closed, "Transport should close.");
}

static async Task CliSmokeScenarioRoutesCommands()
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
    Assert(beforeHome.Message?.Contains("must be homed") == true, "Expected homing rejection.");
    await processor.ProcessAsync("Device001 HOME");
    await WaitForIdleAsync(registry.Devices["Device001"]);
    var move = await processor.ProcessAsync("Device001 MOVEABS 10");
    Assert(move.Message?.Contains("Accepted move") == true, "Expected accepted move.");
    await WaitForIdleAsync(registry.Devices["Device001"]);
    var status = await processor.ProcessAsync("Device001 STATUS");
    Assert(status.Message?.Contains("position=10") == true, $"Expected status to include position=10. Got: {status.Message}");
}
