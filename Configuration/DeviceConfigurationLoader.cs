using System.Text.Json;

namespace SerialPortASCIIDeviceController.Configuration;

public static class DeviceConfigurationLoader
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static IReadOnlyDictionary<string, DeviceConfiguration> Load(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Device configuration file was not found: {path}", path);
        }

        var json = File.ReadAllText(path);
        var devices = JsonSerializer.Deserialize<Dictionary<string, DeviceConfiguration>>(json, SerializerOptions);

        if (devices is null || devices.Count == 0)
        {
            throw new InvalidOperationException("Device configuration must define at least one device.");
        }

        foreach (var (name, config) in devices)
        {
            Validate(name, config);
        }

        return devices;
    }

    private static void Validate(string name, DeviceConfiguration config)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new InvalidOperationException("Device names cannot be empty.");
        }

        if (!string.Equals(config.TransportType, "mock", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Device '{name}' uses unsupported transport '{config.TransportType}'. This demo currently supports 'mock'.");
        }

        if (config.Stage.MinPosition >= config.Stage.MaxPosition)
        {
            throw new InvalidOperationException($"Device '{name}' has invalid stage limits.");
        }

        if (config.Stage.HomePosition < config.Stage.MinPosition || config.Stage.HomePosition > config.Stage.MaxPosition)
        {
            throw new InvalidOperationException($"Device '{name}' home position must be inside the configured limits.");
        }

        if (config.Stage.DefaultVelocity <= 0)
        {
            throw new InvalidOperationException($"Device '{name}' default velocity must be greater than zero.");
        }
    }
}
