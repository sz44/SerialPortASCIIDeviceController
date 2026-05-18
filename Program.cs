using SerialPortASCIIDeviceController.Configuration;
using SerialPortASCIIDeviceController.ConsoleApp;
using SerialPortASCIIDeviceController.Motion;

var configPath = args.Length > 0 ? args[0] : "devices.json";

try
{
    var configuration = DeviceConfigurationLoader.Load(configPath);
    await using var registry = DeviceRegistry.FromConfiguration(configuration);
    await registry.OpenAllAsync();

    var processor = new CommandProcessor(registry);
    var console = new ConsoleUI(processor, registry);
    await console.StartAsync();
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Startup failed: {ex.Message}");
    Environment.ExitCode = 1;
}
