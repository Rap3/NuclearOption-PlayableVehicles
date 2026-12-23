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
        private bool _releaseStop;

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
            _releaseStop = false;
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

            bool stop = ModConfig.ShipAutoStop.Value
                && InputGate.KeyHeld(ModConfig.ForwardKey.Value) && InputGate.KeyHeld(ModConfig.ReverseKey.Value);
            return StepInput(axis, stop, Stick, stop ? ForwardSpeed(ship) : 0f, deltaTime);
        }

        public float StepInput(float axis, bool stop, bool stick, float forwardSpeed, float deltaTime)
        {
            if (stop)
            {
                AutoStop = true;
                _detent = false;
                _releaseStop = true;
                return AutoStopStep(forwardSpeed, deltaTime);
            }
            AutoStop = false;
            if (_releaseStop)
            {
                if (Mathf.Abs(axis) < 0.01f) _releaseStop = false;
                return Value = 0f;
            }

            if (!stick)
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

        private float AutoStopStep(float forwardSpeed, float deltaTime)
        {
            if (Mathf.Abs(forwardSpeed) <= StoppedSpeed)
            {
                Value = 0f;
                return 0f;
            }
            float counter = -Mathf.Sign(forwardSpeed) * Mathf.Clamp01(Mathf.Abs(forwardSpeed) / AutoStopFullSpeed);
            Value = Mathf.MoveTowards(Value, counter, Rate * 2f * deltaTime);
            return Value;
        }

        public void CancelStop()
        {
            if (!AutoStop) return;
            AutoStop = false;
            Value = 0f;
        }

        private static float ForwardSpeed(Ship ship)
            => ship.rb != null ? AlongHull(ship.rb.linearVelocity, ship.transform.forward) : 0f;

        public static float GroundSpeed(Vector3 velocity)
            => Mathf.Sqrt(velocity.x * velocity.x + velocity.z * velocity.z);

        public static float AlongHull(Vector3 velocity, Vector3 forward)
        {
            forward.y = 0f;
            return Vector3.Dot(velocity, forward.normalized);
        }
    }
}
