namespace SerialPortASCIIDeviceController.Motion;

public sealed record CommandResult(
    bool Success,
    string Message,
    StageStatus? Status = null)
{
    public static CommandResult Ok(string message, StageStatus? status = null) => new(true, message, status);
    public static CommandResult Fail(string message, StageStatus? status = null) => new(false, message, status);
}
