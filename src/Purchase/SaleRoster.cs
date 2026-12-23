using Mirage;
using NuclearOption.Networking;
using UnityEngine;

namespace PlayableVehicles
{
    internal static class SaleRoster
    {
        private static uint _serial;
        private static uint _pending;
        private static float _next, _expires;
        public static int Total { get; private set; } = -1;
        public static SaleQuote[] Quotes { get; private set; }
        public static bool Full => Total >= VehicleAccess.MaxVehiclesPerPlayer;

        public static void Reset()
        {
            _pending = 0;
            _next = 0f;
            Total = -1;
            Quotes = null;
        }

        public static void Refresh(Player player, PurchasePoint point, bool naval, bool details)
        {
            float now = Time.unscaledTime;
            if (now >= _expires) { Quotes = null; Total = -1; }
            if (now < _next || point == null || !ClientLink.HostCompatible) return;
            if (++_serial == 0) _serial++;
            _pending = _serial;
            _next = now + 3f;
            var request = new PvRosterRequest
            {
                RequestId = _pending, Kind = point.Kind, PointId = point.Id, Naval = naval, Details = details
            };
            if (NetBridge.IsServer) OnReply(null, PurchaseServer.Roster(player, request));
            else if (NetBridge.IsClientOnly) NetBridge.SendToServer(request, Channel.Reliable);
        }

        public static void OnReply(INetworkPlayer _, PvRoster reply)
        {
            if (_pending == 0 || reply.RequestId != _pending) return;
            _pending = 0;
            Total = reply.Total;
            Quotes = reply.Quotes;
            _next = Time.unscaledTime + 2f;
            _expires = Time.unscaledTime + 6f;
        }
    }
}
