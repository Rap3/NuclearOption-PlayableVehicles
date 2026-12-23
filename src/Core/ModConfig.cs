using BepInEx.Configuration;
using UnityEngine;

namespace PlayableVehicles
{
    internal enum VehicleAccessMode
    {
        Open,
        OwnVehicles,
    }

    internal static class ModConfig
    {
        public static ConfigEntry<KeyCode> ToggleKey { get; private set; }
        public static ConfigEntry<KeyCode> DeployKey { get; private set; }
        public static ConfigEntry<KeyCode> FireControlKey { get; private set; }
        public static ConfigEntry<KeyCode> ProjectileCamKey { get; private set; }
        public static ConfigEntry<KeyCode> BinocularKey { get; private set; }
        public static ConfigEntry<KeyCode> ForwardKey { get; private set; }
        public static ConfigEntry<KeyCode> ReverseKey { get; private set; }
        public static ConfigEntry<KeyCode> LeftKey { get; private set; }
        public static ConfigEntry<KeyCode> RightKey { get; private set; }
        public static ConfigEntry<float> StickDeadZone { get; private set; }
        public static ConfigEntry<bool> GameViewControls { get; private set; }
        public static ConfigEntry<bool> ShipThrottleStick { get; private set; }
        public static ConfigEntry<bool> ShipAutoStop { get; private set; }
        public static ConfigEntry<float> NavalCooldown { get; private set; }
        public static ConfigEntry<KeyCode> ShipBridgeKey { get; private set; }
        public static ConfigEntry<KeyCode> ShipDamageControlKey { get; private set; }
        public static ConfigEntry<bool> ShipCameraRoll { get; private set; }
        public static ConfigEntry<bool> ShipDynamicFov { get; private set; }

        public static ConfigEntry<VehicleAccessMode> VehicleAccess { get; private set; }
        public static ConfigEntry<bool> HostFollowsAccess { get; private set; }
        public static ConfigEntry<bool> AllowSpectatorNeutralVehicles { get; private set; }
        public static ConfigEntry<bool> AllowStaticEmplacements { get; private set; }
        public static ConfigEntry<int> MaxVehiclesPerPlayer { get; private set; }
        public static ConfigEntry<string> UnitBlacklist { get; private set; }
        public static ConfigEntry<string> VehiclePriceOverrides { get; private set; }
        public static ConfigEntry<float> VehiclePriceMultiplier { get; private set; }
        public static ConfigEntry<bool> ApplyMultiplierToCustomPrices { get; private set; }
        public static ConfigEntry<bool> Enabled { get; private set; }
        public static ConfigEntry<float> CooldownLight { get; private set; }
        public static ConfigEntry<float> CooldownAirDefense { get; private set; }
        public static ConfigEntry<float> CooldownTanks { get; private set; }
        public static ConfigEntry<float> CooldownArtillery { get; private set; }

        public static ConfigEntry<bool> AircraftAutopilot { get; private set; }
        public static ConfigEntry<bool> BallisticComputer { get; private set; }
        public static ConfigEntry<bool> AimAtCrosshairPoint { get; private set; }
        public static ConfigEntry<bool> LockAutoTrack { get; private set; }
        public static ConfigEntry<float> LockScreenRadius { get; private set; }
        public static ConfigEntry<float> TurretTraverseScale { get; private set; }

        public static ConfigEntry<bool> ZonalArmor { get; private set; }
        public static ConfigEntry<bool> RequireMod { get; private set; }

        public static ConfigEntry<bool> VanillaPhysics { get; private set; }
        public static ConfigEntry<bool> ModAiDriving { get; private set; }
        public static ConfigEntry<float> AiPhysicsDistance { get; private set; }
        public static ConfigEntry<float> TurnRate { get; private set; }
        public static ConfigEntry<float> Acceleration { get; private set; }
        public static ConfigEntry<float> ThrottleDeadzone { get; private set; }
        public static ConfigEntry<float> FullSteeringSpeed { get; private set; }
        public static ConfigEntry<float> ReverseSpeedFactor { get; private set; }

        public static ConfigEntry<float> MouseSensitivityX { get; private set; }
        public static ConfigEntry<float> MouseSensitivityY { get; private set; }
        public static ConfigEntry<float> CameraMaxDistance { get; private set; }
        public static ConfigEntry<float> SightZoomDefault { get; private set; }
        public static ConfigEntry<float> SightZoomMax { get; private set; }
        public static ConfigEntry<float> BinocularZoom { get; private set; }
        public static ConfigEntry<float> ShakeScale { get; private set; }
        public static ConfigEntry<float> CameraMaxLookUp { get; private set; }
        public static ConfigEntry<float> VehicleOffsetMultiplier { get; private set; }
        public static ConfigEntry<float> CameraLookTau { get; private set; }
        public static ConfigEntry<float> CameraAimTau { get; private set; }
        public static ConfigEntry<float> CameraTau { get; private set; }
        public static ConfigEntry<float> CameraAnimTau { get; private set; }
        public static ConfigEntry<float> CameraZoomTau { get; private set; }
        public static ConfigEntry<float> CameraZoomTauInc { get; private set; }
        public static ConfigEntry<float> SightOffsetX { get; private set; }
        public static ConfigEntry<float> SightOffsetY { get; private set; }
        public static ConfigEntry<float> SightOffsetZ { get; private set; }
        public static ConfigEntry<bool> SightForArtillery { get; private set; }
        public static ConfigEntry<float> CameraCollisionRadius { get; private set; }
        public static ConfigEntry<float> CameraMoveInSpeed { get; private set; }
        public static ConfigEntry<float> CameraMoveOutSpeed { get; private set; }
        public static ConfigEntry<float> ShakeMaxDegrees { get; private set; }
        public static ConfigEntry<float> ShakeFadeout { get; private set; }
        public static ConfigEntry<float> ShakeSpeed { get; private set; }
        public static ConfigEntry<float> RecoilImpulse { get; private set; }
        public static ConfigEntry<float> RecoilStiffness { get; private set; }
        public static ConfigEntry<float> RecoilViscosity { get; private set; }

        public static ConfigEntry<bool> ShowOverlay { get; private set; }
        public static ConfigEntry<float> MinimapLookAhead { get; private set; }
        public static ConfigEntry<float> UnitMarkerScale { get; private set; }
        public static ConfigEntry<float> GunMarkerScale { get; private set; }
        public static ConfigEntry<float> FriendlyIconRange { get; private set; }
        public static ConfigEntry<float> EnemyIconRange { get; private set; }

        public static void Unbind()
        {
            if (UnitBlacklist != null) UnitBlacklist.SettingChanged -= NetBridge.MarkServerRulesChanged;
            if (VehiclePriceOverrides != null) VehiclePriceOverrides.SettingChanged -= NetBridge.MarkServerRulesChanged;
            if (VehiclePriceMultiplier != null) VehiclePriceMultiplier.SettingChanged -= NetBridge.MarkServerRulesChanged;
            if (ApplyMultiplierToCustomPrices != null) ApplyMultiplierToCustomPrices.SettingChanged -= NetBridge.MarkServerRulesChanged;
        }

        public static void Bind(ConfigFile config)
        {
            ToggleKey = config.Bind("Controls", "ToggleKey", KeyCode.F7,
                "Get in the selected vehicle or get out. With your own vehicle depot selected on the map, opens the vehicle shop");
            DeployKey = config.Bind("Controls", "DeployKey", KeyCode.X,
                "Deploy or stow the vehicle (artillery outriggers, radar masts), only while standing still; a deployed vehicle " +
                "can't move. On a tractor it hitches or unhitches a trailer, on a flatbed truck it loads or unloads a container");
            FireControlKey = config.Bind("Controls", "FireControlKey", KeyCode.B,
                "Fire control computer for deployed artillery and missile launchers: pick a target on the map or with " +
                "Target Select, choose direct or indirect fire, the turret aims by itself and you fire with the normal Fire button");
            ProjectileCamKey = config.Bind("Controls", "ProjectileCamKey", KeyCode.V,
                "Projectile camera while driving: press once to arm - the next shell, bullet or missile fired from your " +
                "vehicle takes the camera (the first round of a burst), press again to cancel. The camera returns to the " +
                "vehicle when the projectile's flight ends");
        BinocularKey = config.Bind("Controls", "BinocularKey", KeyCode.LeftShift,
            "Binocular while driving: hold to look through the old third-person zoom (works on every vehicle). The gun " +
            "sight is toggled with the game's Free Look button and only works on vehicles with a cannon");
            ForwardKey = config.Bind("Controls", "ForwardKey", KeyCode.W, "Throttle");
            ReverseKey = config.Bind("Controls", "ReverseKey", KeyCode.S, "Brake / reverse");
            LeftKey = config.Bind("Controls", "LeftKey", KeyCode.A, "Steer left");
            RightKey = config.Bind("Controls", "RightKey", KeyCode.D, "Steer right");
            StickDeadZone = config.Bind("Controls", "StickDeadZone", 0.15f, new ConfigDescription(
                "Gamepad/joystick dead zone for throttle and steering (the game's Move Forward/Back and Move Left/Right " +
                "bindings), as a fraction of the axis travel. Keys always give full throttle and steering",
                new AcceptableValueRange<float>(0f, 0.9f)));
            GameViewControls = config.Bind("Controls", "GameViewControls", true,
                "Use the game's camera controls in vehicles: Pan View / Tilt View (mouse, numpad, gamepad), Zoom View " +
                "(mouse wheel), Free Look to toggle the gun sight (RMB, vehicles with a cannon only) and BinocularKey to look " +
                "through the old third-person binocular (any vehicle), with the sensitivity and inversion from the game's " +
                "control settings. false - the mod's own mouse look (sensitivity from MouseSensitivityX/Y in [Camera])");
            ShipThrottleStick = config.Bind("Ships", "ThrottleStick", true,
                "Ship throttle holds where you leave it, like a real engine telegraph: Throttle and Brake/Reverse keys move " +
                "the set throttle and releasing them keeps it, with a detent at 0% - to reverse you release and press again. " +
                "false - hold the keys to apply throttle, the same as ground vehicles");
            ShipAutoStop = config.Bind("Ships", "AutoStop", true,
                "Holding Throttle and Brake/Reverse together on a ship applies full counter throttle and slows the ship to a " +
                "dead stop, then idles at 0%");
            NavalCooldown = config.Bind("Ships", "NavalCooldown", 30f,
                new ConfigDescription("Cooldown between ship purchases per player (seconds). Set by the host",
                    new AcceptableValueRange<float>(0f, 600f)));
            ShipBridgeKey = config.Bind("Ships", "BridgeCameraKey", KeyCode.C,
                "Toggle bridge view camera while commanding a ship (also available in the ship radial menu)");
            ShipDamageControlKey = config.Bind("Ships", "DamageControlKey", KeyCode.H,
                "Cycle ship damage control mode (Off -> Pump -> Repair -> Both -> Off, also in ship radial menu)");
            ShipCameraRoll = config.Bind("Ships", "CameraRoll", true,
                "Subtle horizon roll with ship turning and wave roll in third-person and bridge views");
            ShipDynamicFov = config.Bind("Ships", "DynamicFov", true,
                "Widen ship camera FOV slightly with speed for a better sense of motion");
            Enabled = config.Bind("Server", "Enabled", true,
                "Master switch, set by the host (ignored on clients). false - the mod's vehicle features are off for " +
                "everyone: no getting into vehicles, no buying or selling at depots and airbases, the GROUND spawn mode is " +
                "hidden. The rest of the mod (armor model, AI driving) keeps running");

            VehicleAccess = config.Bind("Server", "VehicleAccess", VehicleAccessMode.OwnVehicles,
                "Who may get into which vehicle. Set by the host (ignored on clients) or in single player. " +
                "Open - any vehicle of your faction. OwnVehicles - only vehicles you bought at a depot; vehicles brought " +
                "in by a player (helicopter sling, dropped from an aircraft) stay open to the whole faction");
            HostFollowsAccess = config.Bind("Server", "HostFollowsAccess", true,
                "VehicleAccess also applies to the host (and in single player). false - the host may get into any vehicle of their faction");
            AllowSpectatorNeutralVehicles = config.Bind("Server", "AllowSpectatorNeutralVehicles", false,
                "Allow spectators (players without a faction) to drive neutral vehicles (NetworkHQ == null). Set by the host");
            AllowStaticEmplacements = config.Bind("Server", "AllowStaticEmplacements", false,
                "Allow players to take manual control of armed static buildings (bunkers, pillboxes, stationary AA/SAM towers). Does not affect towable trailers or cargo containers. Set by the host");
            MaxVehiclesPerPlayer = config.Bind("Server", "MaxVehiclesPerPlayer", 6, new ConfigDescription(
                "Maximum number of alive purchased vehicles and ships per player. Set by the host",
                new AcceptableValueRange<int>(1, 200)));
            UnitBlacklist = config.Bind("Server", "UnitBlacklist", "",
                new ConfigDescription("Comma-separated unit IDs or names banned from purchase. Set by the host",
                    null, VehicleRuleEditor.AvailabilityDrawer));
            VehiclePriceOverrides = config.Bind("Server", "VehiclePriceOverrides", "",
                new ConfigDescription("Custom purchase prices, e.g. MBT=15M, LightTruck1_AA=500k. Set by the host",
                    null, VehicleRuleEditor.PricesDrawer));
            VehiclePriceMultiplier = config.Bind("Server", "VehiclePriceMultiplier", 1f,
                new ConfigDescription("Global vehicle and ship price multiplier. Set by the host",
                    new AcceptableValueRange<float>(0.1f, 10f), VehicleRuleEditor.MultiplierDrawer));
            ApplyMultiplierToCustomPrices = config.Bind("Server", "ApplyMultiplierToCustomPrices", false,
                "Apply the global multiplier to individual purchase prices. Set by the host");
            UnitBlacklist.SettingChanged += NetBridge.MarkServerRulesChanged;
            VehiclePriceOverrides.SettingChanged += NetBridge.MarkServerRulesChanged;
            VehiclePriceMultiplier.SettingChanged += NetBridge.MarkServerRulesChanged;
            ApplyMultiplierToCustomPrices.SettingChanged += NetBridge.MarkServerRulesChanged;

            var cooldownRange = new AcceptableValueRange<float>(0f, 600f);
            CooldownLight = config.Bind("Server", "PurchaseCooldownLight", 10f, new ConfigDescription(
                "Cooldown after buying a light vehicle (trucks, light vehicles, APCs/IFVs, drones), seconds", cooldownRange));
            CooldownAirDefense = config.Bind("Server", "PurchaseCooldownAirDefense", 15f, new ConfigDescription(
                "Cooldown after buying air defence (AA guns, SAM launchers, radars), seconds", cooldownRange));
            CooldownTanks = config.Bind("Server", "PurchaseCooldownTanks", 25f, new ConfigDescription(
                "Cooldown after buying a tank, seconds", cooldownRange));
            CooldownArtillery = config.Bind("Server", "PurchaseCooldownArtillery", 25f, new ConfigDescription(
                "Cooldown after buying artillery (including rocket artillery), seconds", cooldownRange));

            AircraftAutopilot = config.Bind("Aircraft", "Autopilot", true,
                "While you are in a vehicle, the game's autopilot flies your aircraft: it circles where you left it " +
                "(a helicopter hovers) and holds its height above the terrain. false - the controls are left centred");

            BallisticComputer = config.Bind("Aiming", "BallisticComputer", true,
                "The turret raises the barrel to allow for shell drop, so the shot lands where the crosshair points " +
                "(range is taken along the sight line, like the game's AI turrets). false - the barrel points straight at " +
                "the crosshair and you correct for range yourself using the barrel marker, which shows the impact point");

            LockAutoTrack = config.Bind("Aiming", "LockAutoTrack", true,
                "The turret follows a locked target by itself, with lead. false - the turret follows the crosshair and the " +
                "lead point is shown in the HUD for manual aiming");
            AimAtCrosshairPoint = config.Bind("Aiming", "AimAtCrosshairPoint", true,
                "The barrel converges on the point under the crosshair, so the camera ray and the barrel meet there " +
                "(with the ballistic computer the shot lands on the crosshair). false - the old parallel aiming: the barrel " +
                "keeps the camera ray's direction, the gun marker shows where the shell lands");
            LockScreenRadius = config.Bind("Aiming", "LockScreenRadius", 0.08f,
                new ConfigDescription("How far from the screen centre Target Select looks for a target, as a fraction of the screen height",
                    new AcceptableValueRange<float>(0.01f, 0.5f)));
            TurretTraverseScale = config.Bind("Aiming", "TurretTraverseScale", 1f,
                new ConfigDescription("Multiplier for the turret's own traverse and elevation speed from the vehicle prefab. " +
                    "1 - the game's speeds (a tank turret stays realistically slow), higher - snappier aiming. " +
                    "The gun sight follows the barrel, so this also sets how fast the view settles after a swing",
                    new AcceptableValueRange<float>(0.25f, 3f)));

            RequireMod = config.Bind("Server", "RequireMod", true,
                "Players joining your game must have PlayableVehicles of the same network version: the mod replaces the " +
                "game's vehicles with its own, so a player without it would see different vehicles. Players without the mod " +
                "or with another version are disconnected with a message. Set by the host");
            ZonalArmor = config.Bind("Server", "ZonalArmor", true,
                "Ground vehicles get armor by zone (front, side, rear, roof, belly), hit angle and ricochets, and internal modules " +
                "(engine, ammo, crew, fuel, cargo...) instead of one armor value for the whole vehicle. Applies to all ground " +
                "vehicles, AI ones too. Set by the host (ignored on clients) or in single player");
            ModAiDriving = config.Bind("Server", "ModAiDriving", true,
                "AI vehicles drive on the mod's running gear (tracks or wheels, engine, gearbox, steering), following the " +
                "game's own routes and orders. false - AI vehicles drive with the game's physics. Set by the host");
            AiPhysicsDistance = config.Bind("Server", "AiPhysicsDistance", 1000f,
                new ConfigDescription("AI vehicles closer than this to any player (aircraft, driven vehicle, host camera) use the " +
                    "mod's running gear, farther ones the game's own driving, which is much cheaper for the host. Metres",
                    new AcceptableValueRange<float>(0f, 20000f)));

            VanillaPhysics = config.Bind("Driving", "VanillaPhysics", true,
                "Drive with the same physics as AI vehicles: suspension, grip, and each vehicle's own acceleration and top speed " +
                "on and off road. false - simplified arcade driving (TurnRate and Acceleration below)");
            TurnRate = config.Bind("Driving", "TurnRate", 38f,
                new ConfigDescription("Hull turn rate at full steering, degrees per second (with vanilla physics capped at 57, the AI limit)", new AcceptableValueRange<float>(5f, 180f)));
            Acceleration = config.Bind("Driving", "Acceleration", 14f,
                new ConfigDescription("Arcade physics only: acceleration and braking, m/s per second", new AcceptableValueRange<float>(1f, 60f)));
            ThrottleDeadzone = config.Bind("Driving", "ThrottleDeadzone", 0.1f,
                new ConfigDescription("Vanilla physics: throttle below this fraction (gamepad) counts as no throttle and the vehicle brakes like an AI " +
                    "vehicle would. Partial throttle above it doesn't brake; throttle against the direction of travel brakes", new AcceptableValueRange<float>(0f, 0.5f)));
            FullSteeringSpeed = config.Bind("Driving", "FullSteeringSpeed", 4f,
                new ConfigDescription("Vanilla physics, wheeled vehicles (not tanks): full steering from this speed, weaker below it, " +
                    "none when standing still, m/s", new AcceptableValueRange<float>(0.5f, 20f)));
            ReverseSpeedFactor = config.Bind("Driving", "ReverseSpeedFactor", 0.45f,
                new ConfigDescription("Vanilla physics: top reverse speed as a fraction of the vehicle's top speed",
                    new AcceptableValueRange<float>(0.1f, 1f)));

            MouseSensitivityX = config.Bind("Camera", "MouseSensitivityX", 2.2f,
                new ConfigDescription("Horizontal camera turn per unit of mouse movement, degrees. Only with [Controls] " +
                    "GameViewControls = false (otherwise the game's view sensitivity is used)", new AcceptableValueRange<float>(0.1f, 20f)));
            MouseSensitivityY = config.Bind("Camera", "MouseSensitivityY", 1.4f,
                new ConfigDescription("Vertical camera turn per unit of mouse movement, degrees. Only with [Controls] " +
                    "GameViewControls = false", new AcceptableValueRange<float>(0.1f, 20f)));
            CameraMaxDistance = config.Bind("Camera", "MaxDistance", 25f,
                new ConfigDescription("Furthest the mouse wheel can pull the camera back, metres (the camera always starts as close to the vehicle as the hull allows)",
                    new AcceptableValueRange<float>(3.5f, 100f)));
            SightZoomDefault = config.Bind("Camera", "SightZoomDefault", 4f,
                new ConfigDescription("Gun sight magnification when it is raised (mouse wheel zooms from here up to SightZoomMax)",
                    new AcceptableValueRange<float>(1f, 20f)));
            SightZoomMax = config.Bind("Camera", "SightZoomMax", 12f,
                new ConfigDescription("Maximum gun sight magnification, x", new AcceptableValueRange<float>(2f, 20f)));
        BinocularZoom = config.Bind("Camera", "BinocularZoom", 2f,
            new ConfigDescription("Binocular magnification while held (mouse wheel zooms from here up to SightZoomMax)",
            new AcceptableValueRange<float>(1f, 10f)));
            ShakeScale = config.Bind("Camera", "ShakeScale", 1f,
                new ConfigDescription("Camera shake from shots, hits, explosions, collisions, landings and hard braking (0 - no shake)",
                    new AcceptableValueRange<float>(0f, 2f)));
            CameraMaxLookUp = config.Bind("Camera", "MaxLookUp", 80f,
                new ConfigDescription("How high you can look (and aim) above the horizon, degrees. " +
                    "The turret's own elevation limit still applies", new AcceptableValueRange<float>(10f, 89f)));

            VehicleOffsetMultiplier = config.Bind("Camera", "VehicleOffsetMultiplier", 1f,
                new ConfigDescription("Multiplier for the third-person distance (War Thunder scales the human camera by " +
                    "tpsOffsetMultiplierVehicle = 2.5 when the player sits in a vehicle)", new AcceptableValueRange<float>(0.5f, 4f)));
            CameraLookTau = config.Bind("Camera", "LookTau", 0.05f,
                new ConfigDescription("Camera turn smoothing, seconds (0 - instant turn; too large feels sluggish)",
                    new AcceptableValueRange<float>(0f, 0.3f)));
            CameraAimTau = config.Bind("Camera", "AimTau", 0.12f,
                new ConfigDescription("Aim stabilisation, seconds. On ground vehicles controls how quickly the camera compensates for sustained climbs and descents",
                    new AcceptableValueRange<float>(0.02f, 0.5f)));
            CameraTau = config.Bind("Camera", "Tau", 0.07f,
                new ConfigDescription("Camera position smoothing time, seconds (larger - heavier, lazier camera)",
                    new AcceptableValueRange<float>(0.01f, 1f)));
            CameraAnimTau = config.Bind("Camera", "AnimTau", 0.08f,
                new ConfigDescription("Smoothing of the hull bob (suspension animation), seconds",
                    new AcceptableValueRange<float>(0.01f, 0.5f)));
            CameraZoomTau = config.Bind("Camera", "ZoomTau", 0.06f,
                new ConfigDescription("Gun sight raise/lower smoothing, seconds (same in both directions)",
                    new AcceptableValueRange<float>(0.01f, 0.5f)));
            CameraZoomTauInc = config.Bind("Camera", "ZoomTauInc", 0.25f,
                new ConfigDescription("Extra smoothing added for a moment when the gun sight is raised or lowered, seconds " +
                    "(decays in 0.4 s, as in War Thunder)", new AcceptableValueRange<float>(0f, 1f)));
            SightOffsetX = config.Bind("Camera", "SightOffsetX", 0f,
                new ConfigDescription("Gun sight point offset, turret-local metres: X - right", new AcceptableValueRange<float>(-3f, 3f)));
            SightOffsetY = config.Bind("Camera", "SightOffsetY", 0f,
                new ConfigDescription("Gun sight point offset, turret-local metres: Y - up", new AcceptableValueRange<float>(-3f, 3f)));
            SightOffsetZ = config.Bind("Camera", "SightOffsetZ", 0f,
                new ConfigDescription("Gun sight point offset, turret-local metres: Z - forward", new AcceptableValueRange<float>(-3f, 3f)));
            SightForArtillery = config.Bind("Camera", "SightForArtillery", false,
                "Gun sight (RMB) for self-propelled artillery and MLRS. They fire through the fire mission menu, so by " +
                "default RMB only zooms the third-person view; true - they get the same optic as the rest");
            CameraCollisionRadius = config.Bind("Camera", "CollisionRadius", 0.1f,
                new ConfigDescription("Camera collision sphere radius, metres", new AcceptableValueRange<float>(0.02f, 1f)));
            CameraMoveInSpeed = config.Bind("Camera", "MoveInSpeed", 2f,
                new ConfigDescription("How fast the camera is pulled in by an obstacle, 1/s",
                    new AcceptableValueRange<float>(0.2f, 20f)));
            CameraMoveOutSpeed = config.Bind("Camera", "MoveOutSpeed", 2f,
                new ConfigDescription("How fast the camera is let back out when the obstacle is gone, 1/s",
                    new AcceptableValueRange<float>(0.2f, 20f)));
            ShakeMaxDegrees = config.Bind("Camera", "ShakeMaxDegrees", 2.2f,
                new ConfigDescription("Camera shake amplitude at full trauma, degrees",
                    new AcceptableValueRange<float>(0f, 10f)));
            ShakeFadeout = config.Bind("Camera", "ShakeFadeout", 1.6f,
                new ConfigDescription("How fast the shake trauma fades, units per second",
                    new AcceptableValueRange<float>(0.1f, 10f)));
            ShakeSpeed = config.Bind("Camera", "ShakeSpeed", 16f,
                new ConfigDescription("Shake noise speed", new AcceptableValueRange<float>(1f, 60f)));
            RecoilImpulse = config.Bind("Camera", "RecoilImpulse", 2f,
                new ConfigDescription("Camera kick from a full-strength shot, degrees of peak deflection",
                    new AcceptableValueRange<float>(0f, 4f)));
            RecoilStiffness = config.Bind("Camera", "RecoilStiffness", 90f,
                new ConfigDescription("Recoil spring stiffness (larger - snaps back faster)",
                    new AcceptableValueRange<float>(5f, 500f)));
            RecoilViscosity = config.Bind("Camera", "RecoilViscosity", 14f,
                new ConfigDescription("Recoil spring damping (larger - less wobble)",
                    new AcceptableValueRange<float>(0.5f, 100f)));

            ShowOverlay = config.Bind("Overlay", "ShowOverlay", true,
                "Show the vehicle HUD (crosshair, weapons, status, compass, gun sight). Turn it off only to troubleshoot");
            MinimapLookAhead = config.Bind("Overlay", "MinimapLookAhead", 2000f,
                new ConfigDescription("How far ahead of the vehicle the minimap is centred, metres (aircraft use 4000). 0 - the vehicle is in the centre",
                    new AcceptableValueRange<float>(0f, 4000f)));
            GunMarkerScale = config.Bind("Overlay", "GunMarkerScale", 0.65f,
                new ConfigDescription("Size of the gun impact marker (circle and cross) compared to the vanilla one",
                    new AcceptableValueRange<float>(0.3f, 1.5f)));
            UnitMarkerScale = config.Bind("Overlay", "UnitMarkerScale", 1f,
                new ConfigDescription("Size of friend/foe markers compared to the aircraft HUD (1 = same as in the game)",
                    new AcceptableValueRange<float>(0.2f, 2f)));
            FriendlyIconRange = config.Bind("Overlay", "FriendlyIconRange", 500f,
                new ConfigDescription("Friendly units closer than this are shown with a full icon, further ones as a dot, metres (aircraft always get an icon)",
                    new AcceptableValueRange<float>(0f, 20000f)));
            EnemyIconRange = config.Bind("Overlay", "EnemyIconRange", 3000f,
                new ConfigDescription("Enemy units closer than this are shown with a full icon, further ones as a small marker, metres",
                    new AcceptableValueRange<float>(0f, 20000f)));
        }
    }
}
