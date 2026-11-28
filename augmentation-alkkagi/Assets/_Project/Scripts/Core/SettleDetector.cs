namespace Alkkagi.Core
{
    public enum SettleState
    {
        Idle,
        Moving,
        Settled,
        TimedOut,
    }

    /// <summary>
    /// Decides when a shot's simulation is over. Requires speeds to stay low for a hold time
    /// so a stone briefly stopping mid-bounce does not end the turn.
    /// </summary>
    public sealed class SettleDetector
    {
        private readonly SettleSettings _settings;
        private float _elapsed;
        private float _calmTime;

        public SettleState State { get; private set; } = SettleState.Idle;

        public SettleDetector(SettleSettings settings)
        {
            _settings = settings;
        }

        public void Begin()
        {
            _elapsed = 0f;
            _calmTime = 0f;
            State = SettleState.Moving;
        }

        /// <param name="maxSpeed">Highest speed among all stones still on the board.</param>
        public SettleState Tick(float deltaTime, float maxSpeed)
        {
            if (State != SettleState.Moving) return State;

            _elapsed += deltaTime;
            _calmTime = maxSpeed < _settings.SpeedThreshold ? _calmTime + deltaTime : 0f;

            if (_calmTime >= _settings.HoldSeconds) State = SettleState.Settled;
            else if (_elapsed >= _settings.MaxSimulationSeconds) State = SettleState.TimedOut;

            return State;
        }
    }
}
