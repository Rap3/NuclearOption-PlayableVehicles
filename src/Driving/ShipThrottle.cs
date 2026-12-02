using UnityEngine;

namespace PlayableVehicles
{
    internal sealed class ShipThrottle
    {
        private const float Rate = 0.6f;
        private const float AutoStopFullSpeed = 4f;
        private const float StoppedSpeed = 0.15f;

        public float Value { get; set; }
        public bool AutoStop { get; private set; }
        public bool Stick => ModConfig.ShipThrottleStick.Value;

        private bool _detent;
        private float _detentSign;

        public void Enter(Ship ship)
        {
            Reset();
            if (!Stick || ship == null) return;
            ShipInputs inputs = ship.GetInputs();
            if (inputs == null || float.IsNaN(inputs.throttle)) return;
            Value = Mathf.Clamp(inputs.throttle, -1f, 1f);
        }

        public void Reset()
        {
            Value = 0f;
            AutoStop = false;
            _detent = false;
            _detentSign = 0f;
        }

        public float Step(Ship ship, float deltaTime)
        {
            if (ship == null)
            {
                Value = 0f;
                return 0f;
            }

            float axis = Mathf.Clamp(InputGate.KeyAxis(ModConfig.ForwardKey.Value, ModConfig.ReverseKey.Value)
                + InputGate.JoystickAxis(GameActions.MoveLongitudinal, ModConfig.StickDeadZone.Value), -1f, 1f);

            if (ModConfig.ShipAutoStop.Value
                && InputGate.KeyHeld(ModConfig.ForwardKey.Value) && InputGate.KeyHeld(ModConfig.ReverseKey.Value))
            {
                AutoStop = true;
                return AutoStopStep(ship, deltaTime);
            }
            AutoStop = false;

            if (!Stick)
            {
                Value = axis;
                return Value;
            }

            if (Mathf.Abs(axis) < 0.01f)
            {
                _detent = false;
                return Value;
            }
            if (_detent)
            {
                if (Mathf.Sign(axis) != _detentSign) _detent = false;
                else return Value;
            }

            float next = Value + axis * Rate * deltaTime;
            if ((Value > 0f && next <= 0f) || (Value < 0f && next >= 0f))
            {
                next = 0f;
                _detent = true;
                _detentSign = Mathf.Sign(axis);
            }
            Value = Mathf.Clamp(next, -1f, 1f);
            return Value;
        }

        private float AutoStopStep(Ship ship, float deltaTime)
        {
            float forwardSpeed = ForwardSpeed(ship);
            if (Mathf.Abs(forwardSpeed) <= StoppedSpeed)
            {
                Value = 0f;
                return 0f;
            }
            float counter = -Mathf.Sign(forwardSpeed) * Mathf.Clamp01(Mathf.Abs(forwardSpeed) / AutoStopFullSpeed);
            Value = Mathf.MoveTowards(Value, counter, Rate * 2f * deltaTime);
            return Value;
        }

        private float ForwardSpeed(Ship ship)
        {
            if (ship.rb != null)
            {
                Vector3 velocity = ship.rb.velocity;
                if (velocity.sqrMagnitude > 0.01f) return Vector3.Dot(velocity, ship.transform.forward);
            }
            return ship.speed * Mathf.Sign(Value == 0f ? 1f : Value);
        }
    }
}
