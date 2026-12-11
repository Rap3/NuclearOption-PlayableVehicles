using Mirage;
using UnityEngine;

namespace PlayableVehicles
{
    internal static class AmmoSync
    {
        public const float MinInterval = 0.1f;
        public const float MaxInterval = 1f;
        private const float StaleAfter = 3f;

        public struct View
        {
            public int Loaded;
            public int Total;
            public int Ammo;
            public bool Reloading;
            public float ReloadProgress;
        }

        public static void ServerTick(RemoteDrivers.Session session)
        {
            ServerTickUnit(session.Vehicle, session.Connection, ref session.AmmoSent, ref session.AmmoBuild,
                ref session.AmmoSentCount, ref session.AmmoSentRearm, ref session.NextAmmoTime, ref session.AmmoKeepAliveTime);
        }

        public static void ServerTickShip(ShipRemoteDriver.Session session)
        {
            ServerTickUnit(session.Ship, session.Connection, ref session.AmmoSent, ref session.AmmoBuild,
                ref session.AmmoSentCount, ref session.AmmoSentRearm, ref session.NextAmmoTime, ref session.AmmoKeepAliveTime);
        }

        public static void ServerTickBuilding(BuildingRemoteDriver.Session session)
        {
            ServerTickUnit(session.Building, session.Connection, ref session.AmmoSent, ref session.AmmoBuild,
                ref session.AmmoSentCount, ref session.AmmoSentRearm, ref session.NextAmmoTime, ref session.AmmoKeepAliveTime);
        }

        private static void ServerTickUnit(Unit unit, INetworkPlayer connection,
            ref PvStationAmmo[] sent, ref PvStationAmmo[] build, ref int sentCount, ref bool sentRearm,
            ref float nextAmmoTime, ref float keepAliveTime)
        {
            if (unit == null || connection == null || unit.weaponStations == null) return;
            float now = Time.unscaledTime;
            if (now < nextAmmoTime) return;
            nextAmmoTime = now + MinInterval;

            int count = Mathf.Min(unit.weaponStations.Count, 16);
            if (sent == null || sent.Length != count) sent = new PvStationAmmo[count];
            if (build == null || build.Length != count) build = new PvStationAmmo[count];
            bool changed = sentRearm != unit.HasRequestedRearm || sentCount != count;
            PvStationAmmo[] stations = build;
            for (int i = 0; i < count; i++)
            {
                View v = Local(unit.weaponStations[i]);
                stations[i] = new PvStationAmmo
                {
                    Loaded = Clamp16(v.Loaded),
                    Total = Clamp16(v.Total),
                    Ammo = Clamp16(v.Ammo),
                    Reloading = v.Reloading,
                    ReloadProgress = (byte)Mathf.Clamp(Mathf.RoundToInt(v.ReloadProgress * 255f), 0, 255),
                };
                PvStationAmmo old = sent[i];
                if (old.Loaded != stations[i].Loaded || old.Total != stations[i].Total || old.Ammo != stations[i].Ammo
                    || old.Reloading != stations[i].Reloading || old.ReloadProgress != stations[i].ReloadProgress) changed = true;
            }
            if (!changed && now < keepAliveTime) return;

            build = sent;
            sent = stations;
            sentCount = count;
            sentRearm = unit.HasRequestedRearm;
            keepAliveTime = now + MaxInterval;
            connection.Send(new PvAmmoState
            {
                VehicleId = unit.persistentID.Id,
                RearmRequested = unit.HasRequestedRearm,
                Stations = stations,
            }, Channel.Unreliable);
        }

        private static ushort Clamp16(int value)
        {
            return (ushort)Mathf.Clamp(value, 0, ushort.MaxValue);
        }

        private static uint _vehicleId;
        private static PvStationAmmo[] _stations;
        private static bool _rearmRequested;
        private static float _time = float.NegativeInfinity;

        public static void OnAmmoState(INetworkPlayer _, PvAmmoState message)
        {
            Unit unit = DrivenUnit();
            if (unit == null || unit.persistentID.Id != message.VehicleId) return;
            _vehicleId = message.VehicleId;
            _stations = message.Stations;
            _rearmRequested = message.RearmRequested;
            _time = Time.unscaledTime;
        }

        public static void ClientReset()
        {
            _vehicleId = 0u;
            _stations = null;
            _rearmRequested = false;
            _time = float.NegativeInfinity;
        }

        public static void Clear()
        {
            _vehicleId = 0;
            _stations = null;
            _rearmRequested = false;
            _time = float.NegativeInfinity;
        }

        private static bool HasRemote(Unit unit)
        {
            return IsClientDriver && unit != null && _stations != null
                && unit.persistentID.Id == _vehicleId && Time.unscaledTime - _time < StaleAfter;
        }

        private static bool IsClientDriver => VehicleSession.IsClientDriver || ShipSession.IsClientDriver || BuildingSession.IsClientDriver;

        private static Unit DrivenUnit()
        {
            if (VehicleSession.IsClientDriver) return VehicleSession.Vehicle;
            if (ShipSession.IsClientDriver) return ShipSession.Ship;
            if (BuildingSession.IsClientDriver) return BuildingSession.Building;
            return null;
        }

        public static bool RearmRequested(Unit unit)
        {
            if (unit == null) return false;
            return HasRemote(unit) ? _rearmRequested : unit.HasRequestedRearm;
        }

        public static View Of(Unit unit, WeaponStation station)
        {
            if (station != null && HasRemote(unit))
            {
                int index = unit.weaponStations.IndexOf(station);
                if (index >= 0 && index < _stations.Length)
                {
                    PvStationAmmo s = _stations[index];
                    return new View
                    {
                        Loaded = s.Loaded,
                        Total = s.Total,
                        Ammo = s.Ammo,
                        Reloading = s.Reloading,
                        ReloadProgress = s.ReloadProgress / 255f,
                    };
                }
            }
            return Local(station);
        }

        public static View Local(WeaponStation station)
        {
            var view = new View();
            if (station == null) return view;
            view.Ammo = station.Ammo;
            view.Reloading = station.Reloading;
            foreach (Weapon weapon in station.Weapons)
            {
                if (weapon == null) continue;
                view.Loaded += weapon.GetAmmoLoaded();
                view.Total += weapon.GetAmmoTotal();
                view.ReloadProgress = Mathf.Max(view.ReloadProgress, weapon.GetReloadProgress());
            }
            return view;
        }

        public static string ReadoutOf(Unit unit, WeaponStation station)
        {
            return HasRemote(unit) ? Readout(Of(unit, station)) : station.GetAmmoReadout();
        }

        public static string Readout(View view)
        {
            return view.Total != view.Loaded ? view.Loaded + " / " + view.Ammo : view.Loaded.ToString();
        }
    }
}
