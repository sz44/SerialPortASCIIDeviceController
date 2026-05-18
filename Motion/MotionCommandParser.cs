using System.Globalization;

namespace SerialPortASCIIDeviceController.Motion;

public sealed class MotionCommandParser
{
    public CommandResult TryParse(string input, out MotionCommand? command)
    {
        command = null;

        if (string.IsNullOrWhiteSpace(input))
        {
            return CommandResult.Fail("Enter a device command such as: Device001 HOME");
        }

        var parts = input.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
        {
            return CommandResult.Fail("Device command format is: <device> <command> [value]");
        }

        var deviceName = parts[0];
        var verb = parts[1].ToUpperInvariant();
        var rawPayload = string.Join(' ', parts.Skip(1));

        command = verb switch
        {
            "STATUS" => NoArgument(deviceName, MotionCommandType.Status, rawPayload, parts),
            "HOME" => NoArgument(deviceName, MotionCommandType.Home, rawPayload, parts),
            "STOP" => NoArgument(deviceName, MotionCommandType.Stop, rawPayload, parts),
            "RESET" => NoArgument(deviceName, MotionCommandType.Reset, rawPayload, parts),
            "HELP" => NoArgument(deviceName, MotionCommandType.Help, rawPayload, parts),
            "MOVEABS" => NumericArgument(deviceName, MotionCommandType.MoveAbsolute, rawPayload, parts),
            "MOVEREL" => NumericArgument(deviceName, MotionCommandType.MoveRelative, rawPayload, parts),
            _ => null
        };

        if (command is not null)
        {
            return CommandResult.Ok("Command parsed.");
        }

        if (verb is "MOVEABS" or "MOVEREL")
        {
            return CommandResult.Fail($"Command '{verb}' requires one numeric value.");
        }

        return CommandResult.Fail($"Unknown command '{verb}'. Try: STATUS, HOME, MOVEABS, MOVEREL, STOP, RESET, HELP.");
    }

    private static MotionCommand? NoArgument(
        string deviceName,
        MotionCommandType type,
        string rawPayload,
        string[] parts)
    {
        return parts.Length == 2 ? new MotionCommand(deviceName, type, null, rawPayload) : null;
    }

    private static MotionCommand? NumericArgument(
        string deviceName,
        MotionCommandType type,
        string rawPayload,
        string[] parts)
    {
        if (parts.Length != 3)
        {
            return null;
        }

        if (!double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            return null;
        }

        return new MotionCommand(deviceName, type, value, rawPayload);
    }
}
