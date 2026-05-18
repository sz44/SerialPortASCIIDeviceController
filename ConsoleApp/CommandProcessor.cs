using SerialPortASCIIDeviceController.Motion;

namespace SerialPortASCIIDeviceController.ConsoleApp;

public sealed class CommandProcessor
{
    private readonly DeviceRegistry _registry;
    private readonly MotionCommandParser _parser = new();

    public CommandProcessor(DeviceRegistry registry)
    {
        _registry = registry;
    }

    public async Task<ConsoleCommandResult> ProcessAsync(string input, CancellationToken cancellationToken = default)
    {
        var trimmed = input.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return ConsoleCommandResult.Continue();
        }

        var localCommand = trimmed.ToLowerInvariant();
        if (localCommand is "quit" or "exit")
        {
            return ConsoleCommandResult.Quit("Exiting.");
        }

        if (localCommand == "help")
        {
            return ConsoleCommandResult.Continue(HelpText());
        }

        if (localCommand == "devices")
        {
            return ConsoleCommandResult.Continue(string.Join(Environment.NewLine, _registry.Devices.Keys.Order()));
        }

        if (localCommand == "status")
        {
            return ConsoleCommandResult.Continue(string.Join(Environment.NewLine, _registry.Devices.Values.Select(d => d.Status.ToString())));
        }

        var parseResult = _parser.TryParse(trimmed, out var command);
        if (!parseResult.Success || command is null)
        {
            return ConsoleCommandResult.Continue(parseResult.Message);
        }

        if (!_registry.TryGetDevice(command.DeviceName, out var device) || device is null)
        {
            return ConsoleCommandResult.Continue($"Unknown device '{command.DeviceName}'. Type 'devices' to list configured devices.");
        }

        var result = await device.ExecuteAsync(command, cancellationToken);
        var statusText = result.Status is null ? string.Empty : $"{Environment.NewLine}{result.Status}";
        return ConsoleCommandResult.Continue($"{result.Message}{statusText}");
    }

    private static string HelpText()
    {
        return """
               Local commands:
                 help
                 devices
                 status
                 quit

               Device commands:
                 Device001 STATUS
                 Device001 HOME
                 Device001 MOVEABS 25
                 Device001 MOVEREL -5
                 Device001 STOP
                 Device001 RESET
               """;
    }
}

public sealed record ConsoleCommandResult(bool ShouldQuit, string? Message)
{
    public static ConsoleCommandResult Continue(string? message = null) => new(false, message);
    public static ConsoleCommandResult Quit(string? message = null) => new(true, message);
}
