namespace PlayableVehicles
{
    internal static class ShipAiControl
    {
        public static ShipAI[] Suspend(Ship ship)
        {
            ShipAI[] controllers = ship.GetComponents<ShipAI>();
            for (int i = 0; i < controllers.Length; i++)
                if (controllers[i] == null || !controllers[i].enabled) controllers[i] = null;
            try
            {
                foreach (ShipAI ai in controllers)
                    if (ai != null) ai.enabled = false;
                return controllers;
            }
            catch
            {
                Restore(ref controllers);
                throw;
            }
        }

        public static void Restore(ref ShipAI[] controllers)
        {
            ShipAI[] previous = controllers;
            controllers = null;
            if (previous == null) return;
            foreach (ShipAI ai in previous)
            {
                if (ai == null) continue;
                try { ai.enabled = true; }
                catch (System.Exception e) { ModLog.Error("Ship AI restore failed: " + e); }
            }
        }
    }
}
