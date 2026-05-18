namespace SerialPortASCIIDeviceController.Motion;

public sealed record StageStatus(
    string DeviceName,
    StageState State,
    double CurrentPosition,
    double? TargetPosition,
    double MinPosition,
    double MaxPosition,
    double Velocity,
    bool IsHomed,
    string? LastFault)
{
    public override string ToString()
    {
        var target = TargetPosition.HasValue ? TargetPosition.Value.ToString("0.###") : "none";
        var fault = string.IsNullOrWhiteSpace(LastFault) ? "none" : LastFault;
        return $"{DeviceName}: state={State}, position={CurrentPosition:0.###}, target={target}, " +
               $"limits=[{MinPosition:0.###}, {MaxPosition:0.###}], velocity={Velocity:0.###}, homed={IsHomed}, fault={fault}";
    }
}
