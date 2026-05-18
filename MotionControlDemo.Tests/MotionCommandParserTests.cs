using SerialPortASCIIDeviceController.Motion;

namespace MotionControlDemo.Tests;

public sealed class MotionCommandParserTests
{
    [Fact]
    public void TryParse_WithValidNumericCommand_ReturnsMoveAbsoluteCommand()
    {
        var parser = new MotionCommandParser();

        var result = parser.TryParse("Device001 MOVEABS 25.5", out var command);

        Assert.True(result.Success, result.Message);
        var parsedCommand = Assert.IsType<MotionCommand>(command);
        Assert.Equal(MotionCommandType.MoveAbsolute, parsedCommand.Type);
        Assert.Equal(25.5, parsedCommand.Value);
    }

    [Fact]
    public void TryParse_WithUnknownCommand_ReturnsUsefulFailure()
    {
        var parser = new MotionCommandParser();

        var result = parser.TryParse("Device001 JOG 5", out _);

        Assert.False(result.Success);
        Assert.Contains("Unknown command", result.Message);
    }

    [Fact]
    public void TryParse_WithInvalidNumericArgument_ReturnsUsefulFailure()
    {
        var parser = new MotionCommandParser();

        var result = parser.TryParse("Device001 MOVEABS abc", out _);

        Assert.False(result.Success);
        Assert.Contains("numeric", result.Message);
    }
}
