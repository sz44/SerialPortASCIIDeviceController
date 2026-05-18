namespace SerialPortASCIIDeviceController.Motion;

public enum MotionCommandType
{
    Status,
    Home,
    MoveAbsolute,
    MoveRelative,
    Stop,
    Reset,
    Help
}

public sealed record MotionCommand(
    string DeviceName,
    MotionCommandType Type,
    double? Value,
    string RawText);
