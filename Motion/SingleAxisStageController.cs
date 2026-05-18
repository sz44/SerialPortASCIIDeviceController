using SerialPortASCIIDeviceController.Configuration;
using SerialPortASCIIDeviceController.Transport;

namespace SerialPortASCIIDeviceController.Motion;

public sealed class SingleAxisStageController : IAsyncDisposable
{
    private readonly object _sync = new();
    private readonly StageConfiguration _config;
    private readonly IDeviceTransport _transport;
    private CancellationTokenSource? _motionCancellation;
    private Task? _motionTask;
    private StageState _state = StageState.Disconnected;
    private double _currentPosition;
    private double? _targetPosition;
    private bool _isHomed;
    private string? _lastFault;

    public SingleAxisStageController(string deviceName, StageConfiguration config, IDeviceTransport transport)
    {
        DeviceName = deviceName;
        _config = config;
        _transport = transport;
        _currentPosition = config.HomePosition;
        _transport.MessageReceived += OnTransportMessageReceived;
        _transport.ConnectionStateChanged += OnConnectionStateChanged;
    }

    public string DeviceName { get; }
    public event EventHandler<DeviceMessage>? MessageReceived;

    public StageStatus Status
    {
        get
        {
            lock (_sync)
            {
                return Snapshot();
            }
        }
    }

    public async Task OpenAsync(CancellationToken cancellationToken = default)
    {
        await _transport.OpenAsync(cancellationToken);
        lock (_sync)
        {
            if (_state == StageState.Disconnected)
            {
                _state = StageState.Idle;
            }
        }
    }

    public async Task<CommandResult> ExecuteAsync(MotionCommand command, CancellationToken cancellationToken = default)
    {
        return command.Type switch
        {
            MotionCommandType.Status => CommandResult.Ok(Status.ToString(), Status),
            MotionCommandType.Help => CommandResult.Ok(HelpText()),
            MotionCommandType.Home => await StartHomeAsync(command, cancellationToken),
            MotionCommandType.MoveAbsolute => await StartMoveAsync(command, command.Value!.Value, cancellationToken),
            MotionCommandType.MoveRelative => await StartRelativeMoveAsync(command, cancellationToken),
            MotionCommandType.Stop => await StopAsync(cancellationToken),
            MotionCommandType.Reset => await ResetAsync(cancellationToken),
            _ => CommandResult.Fail("Unsupported command.")
        };
    }

    public async ValueTask DisposeAsync()
    {
        await StopMotionTaskAsync();
        _transport.MessageReceived -= OnTransportMessageReceived;
        _transport.ConnectionStateChanged -= OnConnectionStateChanged;
        await _transport.DisposeAsync();
    }

    private async Task<CommandResult> StartHomeAsync(MotionCommand command, CancellationToken cancellationToken)
    {
        var guard = TryPrepareMotion(StageState.Homing, _config.HomePosition, requiresHomed: false);
        if (!guard.Success)
        {
            return guard;
        }

        await _transport.WriteAsync(command.RawText, cancellationToken);
        StartMotionWorker(_config.HomePosition, StageState.Homing);
        return CommandResult.Ok($"Accepted HOME for {DeviceName}.");
    }

    private async Task<CommandResult> StartRelativeMoveAsync(MotionCommand command, CancellationToken cancellationToken)
    {
        double target;
        lock (_sync)
        {
            target = _currentPosition + command.Value!.Value;
        }

        return await StartMoveAsync(command, target, cancellationToken);
    }

    private async Task<CommandResult> StartMoveAsync(MotionCommand command, double target, CancellationToken cancellationToken)
    {
        var guard = TryPrepareMotion(StageState.Moving, target, requiresHomed: true);
        if (!guard.Success)
        {
            return guard;
        }

        await _transport.WriteAsync(command.RawText, cancellationToken);
        StartMotionWorker(target, StageState.Moving);
        return CommandResult.Ok($"Accepted move for {DeviceName}; target={target:0.###}.");
    }

    private CommandResult TryPrepareMotion(StageState motionState, double target, bool requiresHomed)
    {
        lock (_sync)
        {
            if (_state == StageState.Disconnected)
            {
                return CommandResult.Fail($"{DeviceName} is disconnected.", Snapshot());
            }

            if (_state == StageState.Faulted)
            {
                return CommandResult.Fail($"{DeviceName} is faulted; RESET is required before motion.", Snapshot());
            }

            if (_state is StageState.Homing or StageState.Moving)
            {
                return CommandResult.Fail($"{DeviceName} is busy; wait for idle or send STOP.", Snapshot());
            }

            if (requiresHomed && !_isHomed)
            {
                return CommandResult.Fail($"{DeviceName} must be homed before move commands.", Snapshot());
            }

            if (target < _config.MinPosition || target > _config.MaxPosition)
            {
                _state = StageState.Faulted;
                _targetPosition = null;
                _lastFault = $"Target {target:0.###} is outside soft limits [{_config.MinPosition:0.###}, {_config.MaxPosition:0.###}].";
                Publish(_lastFault, DeviceMessageSeverity.Error);
                return CommandResult.Fail($"{DeviceName} entered fault: {_lastFault}", Snapshot());
            }

            _state = motionState;
            _targetPosition = target;
            _lastFault = null;
            _motionCancellation = new CancellationTokenSource();
            return CommandResult.Ok("Motion prepared.", Snapshot());
        }
    }

    private async Task<CommandResult> StopAsync(CancellationToken cancellationToken)
    {
        CancellationTokenSource? cancellation;
        lock (_sync)
        {
            if (_state is not (StageState.Homing or StageState.Moving))
            {
                return CommandResult.Ok($"{DeviceName} is not moving.", Snapshot());
            }

            cancellation = _motionCancellation;
        }

        await _transport.WriteAsync("STOP", cancellationToken);
        cancellation?.Cancel();
        return CommandResult.Ok($"Stop requested for {DeviceName}.");
    }

    private async Task<CommandResult> ResetAsync(CancellationToken cancellationToken)
    {
        await StopMotionTaskAsync();
        await _transport.WriteAsync("RESET", cancellationToken);

        lock (_sync)
        {
            _state = StageState.Idle;
            _targetPosition = null;
            _lastFault = null;
            return CommandResult.Ok($"{DeviceName} reset complete.", Snapshot());
        }
    }

    private void StartMotionWorker(double target, StageState motionState)
    {
        CancellationToken token;
        lock (_sync)
        {
            token = _motionCancellation!.Token;
        }

        _motionTask = Task.Run(() => RunMotionAsync(target, motionState, token), CancellationToken.None);
    }

    private async Task RunMotionAsync(double target, StageState motionState, CancellationToken cancellationToken)
    {
        var start = Status.CurrentPosition;
        var distance = Math.Abs(target - start);
        var durationMs = Math.Max(_config.SimulatedResponseDelayMs, (int)(distance / _config.DefaultVelocity * 1000));
        var steps = Math.Max(3, Math.Min(25, durationMs / 100));

        try
        {
            Publish(motionState == StageState.Homing ? "Homing started." : $"Move started toward {target:0.###}.");

            for (var step = 1; step <= steps; step++)
            {
                await Task.Delay(durationMs / steps, cancellationToken);
                var fraction = (double)step / steps;
                lock (_sync)
                {
                    _currentPosition = start + (target - start) * fraction;
                }
            }

            lock (_sync)
            {
                _currentPosition = target;
                _targetPosition = null;
                _state = StageState.Idle;
                if (motionState == StageState.Homing)
                {
                    _isHomed = true;
                }
            }

            Publish(motionState == StageState.Homing
                ? $"Home complete at {_currentPosition:0.###}."
                : $"Move complete at {_currentPosition:0.###}.");
        }
        catch (OperationCanceledException)
        {
            lock (_sync)
            {
                _targetPosition = null;
                if (_state is StageState.Homing or StageState.Moving)
                {
                    _state = StageState.Idle;
                }
            }

            Publish($"Motion stopped at {Status.CurrentPosition:0.###}.", DeviceMessageSeverity.Warning);
        }
    }

    private async Task StopMotionTaskAsync()
    {
        Task? task;
        CancellationTokenSource? cancellation;
        lock (_sync)
        {
            task = _motionTask;
            cancellation = _motionCancellation;
        }

        cancellation?.Cancel();
        if (task is not null)
        {
            try
            {
                await task.WaitAsync(TimeSpan.FromSeconds(1));
            }
            catch (OperationCanceledException)
            {
            }
            catch (TimeoutException)
            {
            }
        }

        cancellation?.Dispose();
        lock (_sync)
        {
            if (ReferenceEquals(_motionCancellation, cancellation))
            {
                _motionCancellation = null;
                _motionTask = null;
            }
        }
    }

    private StageStatus Snapshot()
    {
        return new StageStatus(
            DeviceName,
            _state,
            _currentPosition,
            _targetPosition,
            _config.MinPosition,
            _config.MaxPosition,
            _config.DefaultVelocity,
            _isHomed,
            _lastFault);
    }

    private void OnTransportMessageReceived(object? sender, DeviceMessage message)
    {
        MessageReceived?.Invoke(this, message);
    }

    private void OnConnectionStateChanged(object? sender, DeviceConnectionState state)
    {
        if (state == DeviceConnectionState.Closed)
        {
            lock (_sync)
            {
                _state = StageState.Disconnected;
            }
        }
    }

    private void Publish(string text, DeviceMessageSeverity severity = DeviceMessageSeverity.Info)
    {
        MessageReceived?.Invoke(this, new DeviceMessage(DeviceName, text, DateTimeOffset.Now, severity));
    }

    private static string HelpText()
    {
        return "Device commands: STATUS, HOME, MOVEABS <position>, MOVEREL <delta>, STOP, RESET, HELP";
    }
}
