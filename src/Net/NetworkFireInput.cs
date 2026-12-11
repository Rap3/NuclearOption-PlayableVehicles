using System;

namespace PlayableVehicles
{
    internal sealed class NetworkFireInput
    {
        private const float Timeout = 0.5f;
        private const int MaxPending = 8;
        public byte Presses { get; private set; }
        private int _pressStation = -1;
        private byte _recentCount;
        private float _lastPress = float.NegativeInfinity;
        private int _station = -1;
        private float _lastInput = float.NegativeInfinity;
        private bool _held;
        private int _pending;

        public void RecordPress(int station, float now)
        {
            if (station < 0 || station >= byte.MaxValue) return;
            Presses = unchecked((byte)(Presses + 1));
            _recentCount = station == _pressStation && now - _lastPress <= Timeout
                ? (byte)Math.Min(MaxPending, _recentCount + 1) : (byte)1;
            _pressStation = station;
            _lastPress = now;
        }

        public byte RecentPresses(int station, float now) => station == _pressStation && now - _lastPress <= Timeout ? _recentCount : (byte)0;
        public bool Fresh(float now) => now - _lastInput <= Timeout;

        public void Receive(bool held, byte presses, byte recentPresses, int station, float now)
        {
            if (!Fresh(now) || station != _station) _pending = 0;
            int delta = unchecked((byte)(presses - Presses));
            if (station >= 0)
                _pending = Math.Min(MaxPending, _pending + Math.Min(delta, (int)recentPresses));
            Presses = presses;
            _station = station;
            _held = held;
            _lastInput = now;
        }

        public bool Consume(float now)
        {
            if (!Fresh(now)) return false;
            if (_pending == 0) return _held;
            _pending--;
            return true;
        }
    }
}
