# Serial Port ASCII Device Controller

A small C# motion-control demo that models a single-axis stage controlled over an RS232-style ASCII command channel.

The project is intentionally hardware-independent for interviews: the default transport is a mock serial transport that behaves asynchronously, emits timestamped device messages, and leaves a clear place for a future `SerialPortTransport`.

## Architecture

```mermaid
flowchart LR
    CLI[Console UI] --> Processor[Command Processor]
    Processor --> Parser[Motion Command Parser]
    Processor --> Registry[Device Registry]
    Registry --> Stage[Single-Axis Stage Controller]
    Stage --> Transport[IDeviceTransport]
    Transport --> Mock[Mock Serial Transport]
```

## Run

```powershell
dotnet run --project SerialPortASCIIDeviceController.csproj
```

## Demo Script

```text
help
devices
Device001 MOVEABS 25
Device001 HOME
# Wait for "Home complete" before entering the next motion command.
Device001 STATUS
Device001 MOVEABS 25
# Wait for "Move complete" before entering the next motion command.
Device001 MOVEREL -5
Device001 MOVEABS 200
Device001 RESET
Device001 STATUS
quit
```

## Supported Device Commands

- `STATUS` - report state, position, target, limits, homed flag, and last fault.
- `HOME` - home the axis before motion commands are allowed.
- `MOVEABS <position>` - move to an absolute position.
- `MOVEREL <delta>` - move relative to the current position.
- `STOP` - cancel active motion and return to idle.
- `RESET` - clear a fault.
- `HELP` - list device commands.

## Design Notes

- The console only handles input and output.
- `CommandProcessor` routes local CLI commands and device commands.
- `SingleAxisStageController` owns motion state and safety validation.
- `IDeviceTransport` isolates hardware communication from motion logic.
- `MockSerialTransport` simulates asynchronous RS232 messages for reliable demos and tests.

## Test

The test project is a small no-package runner so it works without NuGet access:

```powershell
dotnet run --project MotionControlDemo.Tests/MotionControlDemo.Tests.csproj
```
