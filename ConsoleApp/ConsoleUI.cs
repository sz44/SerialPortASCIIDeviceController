using SerialPortASCIIDeviceController.Motion;
using SerialPortASCIIDeviceController.Transport;

namespace SerialPortASCIIDeviceController.ConsoleApp;

public sealed class ConsoleUI
{
    private readonly CommandProcessor _processor;
    private readonly DeviceRegistry _registry;
    private readonly object _consoleLock = new();

    public ConsoleUI(CommandProcessor processor, DeviceRegistry registry)
    {
        _processor = processor;
        _registry = registry;
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        _registry.MessageReceived += OnMessageReceived;

        try
        {
            WriteLine("Motion control demo started. Type 'help' for commands.");
            while (!cancellationToken.IsCancellationRequested)
            {
                Write("> ");
                var input = Console.ReadLine();
                if (input is null)
                {
                    break;
                }

                var result = await _processor.ProcessAsync(input, cancellationToken);
                if (!string.IsNullOrWhiteSpace(result.Message))
                {
                    WriteLine(result.Message);
                }

                if (result.ShouldQuit)
                {
                    break;
                }
            }
        }
        finally
        {
            _registry.MessageReceived -= OnMessageReceived;
        }
    }

    private void OnMessageReceived(object? sender, DeviceMessage message)
    {
        var severity = message.Severity == DeviceMessageSeverity.Info ? "INFO" : message.Severity.ToString().ToUpperInvariant();
        WriteLine($"[{message.Timestamp:HH:mm:ss.fff}] [{message.DeviceName}] [{severity}] {message.Text}");
    }

    private void WriteLine(string text)
    {
        lock (_consoleLock)
        {
            Console.WriteLine(text);
        }
    }

    private void Write(string text)
    {
        lock (_consoleLock)
        {
            Console.Write(text);
        }
    }
}
