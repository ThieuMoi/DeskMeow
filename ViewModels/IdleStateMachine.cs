using System;

namespace DeskCat.ViewModels;

public enum CatIdleState
{
    Active,
    Daydream,
    Sleepy,
    WakingUp
}

public sealed class IdleStateMachine
{
    public const double WakeDurationSeconds = 0.4;

    private DateTime _lastInputUtc;
    private DateTime _wakeStartUtc;

    public IdleStateMachine(DateTime? initialUtc = null)
    {
        _lastInputUtc = initialUtc ?? DateTime.UtcNow;
    }

    public CatIdleState State { get; private set; } = CatIdleState.Active;
    public double DaydreamSeconds { get; set; } = 30.0;
    public double SleepySeconds { get; set; } = 120.0;

    public void OnInput(DateTime utcNow)
    {
        _lastInputUtc = utcNow;
        if (State is CatIdleState.Daydream or CatIdleState.Sleepy)
        {
            State = CatIdleState.WakingUp;
            _wakeStartUtc = utcNow;
        }
    }

    public CatIdleState Update(DateTime utcNow)
    {
        if (State == CatIdleState.WakingUp)
        {
            if ((utcNow - _wakeStartUtc).TotalSeconds >= WakeDurationSeconds)
            {
                State = CatIdleState.Active;
            }
            return State;
        }

        double idleSeconds = (utcNow - _lastInputUtc).TotalSeconds;
        double sleepyThreshold = Math.Max(0.0, SleepySeconds);
        double daydreamThreshold = Math.Max(0.0, DaydreamSeconds);

        if (idleSeconds >= sleepyThreshold)
        {
            State = CatIdleState.Sleepy;
        }
        else if (idleSeconds >= daydreamThreshold)
        {
            State = CatIdleState.Daydream;
        }
        else
        {
            State = CatIdleState.Active;
        }

        return State;
    }
}
