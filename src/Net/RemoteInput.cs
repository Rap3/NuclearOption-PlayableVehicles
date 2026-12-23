namespace PlayableVehicles
{
    internal struct RemoteInput
    {
        private const float MinInterval = 0.03f;
        private bool _received;
        private ushort _seq;
        private float _next;

        public bool Accept(ushort seq, float now, out int delta)
        {
            delta = 0;
            if (now < _next) return false;
            delta = _received ? unchecked((short)(seq - _seq)) : 1;
            if (delta <= 0) return false;
            _received = true;
            _seq = seq;
            _next = now + MinInterval;
            return true;
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static bool ValidAim(float x, float y, float z, float dx, float dy, float dz, float time)
            => Finite(x) && Finite(y) && Finite(z) && Finite(dx) && Finite(dy) && Finite(dz) && Finite(time);

        public static bool Valid(PvBuildingInput m)
            => ValidAim(m.AimX, m.AimY, m.AimZ, m.AimDirX, m.AimDirY, m.AimDirZ, m.ClientTime);

        public static bool Valid(PvShipInput m)
            => Finite(m.Throttle) && Finite(m.Steer)
                && ValidAim(m.AimX, m.AimY, m.AimZ, m.AimDirX, m.AimDirY, m.AimDirZ, m.ClientTime);

        public static bool ValidRotation(PvInput m)
        {
            float norm = m.RotX * m.RotX + m.RotY * m.RotY + m.RotZ * m.RotZ + m.RotW * m.RotW;
            return norm > 0.5f && norm < 1.5f;
        }

        public static bool Valid(PvInput m)
            => m.MissionMode <= FireMode.Missile && Finite(m.Throttle) && Finite(m.Steer)
                && ValidAim(m.AimX, m.AimY, m.AimZ, m.AimDirX, m.AimDirY, m.AimDirZ, m.ClientTime)
                && Finite(m.PosX) && Finite(m.PosY) && Finite(m.PosZ)
                && ValidRotation(m)
                && Finite(m.VelX) && Finite(m.VelY) && Finite(m.VelZ);
    }
}
