namespace SerialPortASCIIDeviceController.Transport;

public enum DeviceConnectionState
{
    Closed,
    Opening,
    Open,
    Closing,
    Faulted
}
