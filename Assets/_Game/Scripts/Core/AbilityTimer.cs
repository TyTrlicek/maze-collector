using System;

namespace MazeCollector
{
    public enum AbilityState
    {
        Ready,
        Active,
        Recharging
    }

    /// <summary>
    /// Pure C# timing for a use-then-recharge ability: ready, active for a while, then recharging for a while.
    /// The recharge starts when the effect ends. Kept free of Unity types so it can be unit tested.
    /// </summary>
    public sealed class AbilityTimer
    {
        float _elapsed;

        public float Duration { get; }
        public float Cooldown { get; }
        public AbilityState State { get; private set; } = AbilityState.Ready;

        public event Action Activated;
        public event Action Ended;
        public event Action BecameReady;

        public AbilityTimer(float duration, float cooldown)
        {
            Duration = Math.Max(0.01f, duration);
            Cooldown = Math.Max(0.01f, cooldown);
        }

        public bool IsReady => State == AbilityState.Ready;
        public bool IsActive => State == AbilityState.Active;

        /// <summary>For the HUD ring: 1 when ready, draining 1 to 0 while active, filling 0 to 1 while recharging.</summary>
        public float Charge
        {
            get
            {
                switch (State)
                {
                    case AbilityState.Active: return 1f - _elapsed / Duration;
                    case AbilityState.Recharging: return _elapsed / Cooldown;
                    default: return 1f;
                }
            }
        }

        public float SecondsLeftActive => State == AbilityState.Active ? Duration - _elapsed : 0f;
        public float SecondsUntilReady => State == AbilityState.Recharging ? Cooldown - _elapsed : 0f;

        public bool TryActivate()
        {
            if (State != AbilityState.Ready) return false;
            State = AbilityState.Active;
            _elapsed = 0f;
            Activated?.Invoke();
            return true;
        }

        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            if (State == AbilityState.Active)
            {
                _elapsed += dt;
                if (_elapsed >= Duration)
                {
                    State = AbilityState.Recharging;
                    _elapsed = 0f;
                    Ended?.Invoke();
                }
            }
            else if (State == AbilityState.Recharging)
            {
                _elapsed += dt;
                if (_elapsed >= Cooldown)
                {
                    State = AbilityState.Ready;
                    _elapsed = 0f;
                    BecameReady?.Invoke();
                }
            }
        }

        public void Reset()
        {
            State = AbilityState.Ready;
            _elapsed = 0f;
        }
    }
}
