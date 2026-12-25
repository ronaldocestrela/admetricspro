namespace UnitTests.Frontend.Common;

/// <summary>
/// Relógio falso com <see cref="CreateTimer"/> para avançar <c>Task.Delay</c> nos testes bUnit.
/// </summary>
public sealed class FakeTimeProvider : TimeProvider
{
    private readonly object _sync = new();
    private readonly List<FakeTimer> _timers = [];
    private DateTimeOffset _utcNow;

    /// <summary>
    /// Inicializa o relógio no instante informado.
    /// </summary>
    /// <param name="utcNow">Instante UTC inicial.</param>
    public FakeTimeProvider(DateTimeOffset utcNow) => _utcNow = utcNow;

    /// <summary>
    /// Indica se há timer aguardando o próximo avanço.
    /// </summary>
    public bool HasPendingTimers
    {
        get
        {
            lock (_sync)
            {
                return _timers.Exists(timer => timer.IsPending);
            }
        }
    }

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow()
    {
        lock (_sync)
        {
            return _utcNow;
        }
    }

    /// <inheritdoc />
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        ArgumentNullException.ThrowIfNull(callback);
        var timer = new FakeTimer(this, callback, state);
        lock (_sync)
        {
            _timers.Add(timer);
        }

        timer.Change(dueTime, period);
        return timer;
    }

    /// <summary>
    /// Avança o relógio e dispara os timers vencidos.
    /// </summary>
    /// <param name="delta">Intervalo a avançar.</param>
    public void Advance(TimeSpan delta)
    {
        List<FakeTimer> due;
        lock (_sync)
        {
            _utcNow += delta;
            due = _timers.FindAll(timer => timer.IsDue(_utcNow));
        }

        foreach (var timer in due)
        {
            timer.Fire(_utcNow);
        }
    }

    private void Remove(FakeTimer timer)
    {
        lock (_sync)
        {
            _timers.Remove(timer);
        }
    }

    private sealed class FakeTimer : ITimer
    {
        private readonly FakeTimeProvider _owner;
        private readonly TimerCallback _callback;
        private readonly object? _state;
        private readonly object _sync = new();
        private TimeSpan _period = Timeout.InfiniteTimeSpan;
        private DateTimeOffset? _dueAt;
        private bool _disposed;

        public FakeTimer(FakeTimeProvider owner, TimerCallback callback, object? state)
        {
            _owner = owner;
            _callback = callback;
            _state = state;
        }

        public bool IsPending
        {
            get
            {
                lock (_sync)
                {
                    return !_disposed && _dueAt is not null;
                }
            }
        }

        public bool IsDue(DateTimeOffset utcNow)
        {
            lock (_sync)
            {
                return !_disposed && _dueAt is DateTimeOffset due && due <= utcNow;
            }
        }

        public void Fire(DateTimeOffset utcNow)
        {
            lock (_sync)
            {
                if (_disposed || _dueAt is not DateTimeOffset due || due > utcNow)
                {
                    return;
                }

                if (_period == Timeout.InfiniteTimeSpan || _period <= TimeSpan.Zero)
                {
                    _dueAt = null;
                }
                else
                {
                    _dueAt = utcNow + _period;
                }
            }

            _callback(_state);
        }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    return false;
                }

                _period = period;
                if (dueTime == Timeout.InfiniteTimeSpan)
                {
                    _dueAt = null;
                }
                else
                {
                    _dueAt = _owner.GetUtcNow() + dueTime;
                }

                return true;
            }
        }

        public void Dispose()
        {
            lock (_sync)
            {
                _disposed = true;
                _dueAt = null;
            }

            _owner.Remove(this);
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
