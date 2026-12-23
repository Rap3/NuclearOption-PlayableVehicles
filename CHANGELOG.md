# Changelog

## 1.2.7 (Pre-release)

**Nuclear Option 0.35 Cold Front · Unity 6 · Network protocol 21**
Update the host and all participating clients together. The public build excludes the developer menu, debug server and driving telemetry.

### Ground vehicles

- Reworked wheel slip, brake lock, axle torque distribution and grip recovery as wheels unload and touch down.
- Simulate each track independently. Belt contact between rollers, suspension damping and load transfer now affect obstacle clearance, side slopes, diagonal articulation and rollover.
- Adjusted track steering at speed, pivot turns, uphill gear selection and engine braking.
- Read terrain masks on Inverno and Heartland. Wheels lose more mobility than tracks in deep snow. Disabled sand dust on snow.
- Updated the HLT CEV and both HLT TBM launchers to steer on two front axles. Launchers appear stowed in previews and on purchase. Outriggers follow deployment and must retract before driving.
- Check terrain at all four corners when placing vehicles at airbases. Preserve Hold orders during player control.

### Ships

- Check water depth, hull clearance, departure path and nearby ships before purchase.
- Prevent ship AI from resetting player throttle and rudder. Improved heading hold and neutral recovery after auto-stop. The helm HUD shows speed over ground, sternway and the held heading.

### Cameras, HUD and weapons

- Scale camera response to impacts, landings, braking and damage by vehicle mass and class. Smooth bumps and zoom changes, retract the camera near obstacles and restore sight zoom after binocular use.
- Hide the ready ring for obstructed shots.

### Shop

- Updated the resale list to show occupied slots and explain blocked sales. The host checks ownership, condition, movement and distance before confirming a refund.

### Compatibility, multiplayer and performance

- Aligned four Aryx HLT chassis and five tracked profiles with their models.
- Reject stale or invalid inputs. Reset control and network state between missions.
- Reduced distant AI searches, off-screen marker work, ship status texture uploads and redundant observer turret updates.

## 1.2.6 (Pre-release)

### Ships and aircraft

- Purchased ships now spawn at the water surface. This fixes the OTB-31 landing craft sinking immediately after purchase.
- Fixed a multiplayer issue that prevented players from spawning aircraft on the flight deck of a ship purchased by another player.
- Naval supply containers now restore **10 percentage points** of a ship's damage-control reserve with each successful ammunition resupply, up to 100%.

### Projectile Camera

- Fixed camera support for ships and static emplacements. On ships, the camera waits for the selected weapon group even while AI turrets are firing. If multiple groups use the same missile type and the launch source is ambiguous, the camera keeps waiting.

### Ground vehicles and damage

- Fixed wheeled and tracked vehicles slowly rolling or sliding down gentle slopes.
- Added ground vehicle cruise control. Toggle it from the radial menu or with the engine-toggle binding. Braking or applying reverse throttle cancels it.
- Fixed self-damage from direct hits, splash, and shrapnel on player-controlled ground vehicles and ships. The fix also covers internal module damage when zonal armor is enabled.
- Fixed air-defense fire control rejecting low-flying aircraft and missiles as ground targets.

### Multiplayer

- Quick trigger taps on ships and static emplacements are carried across input updates so they can survive a dropped packet. The host expires stale fire input and clears stale ship steering.
- Fixed delayed shop replies being applied to a newer vehicle or ship purchase request.
- Reduced repeated ammunition calculations on the host.

### Server settings

- Hosts can override purchase prices, block individual units from purchase, and set a combined limit for purchased vehicles and ships. The default is 6 active units per player.
- Hosts can allow spectators to drive neutral vehicles and apply the `OwnVehicles` access rule to ships.
- ConfigurationManager (F1) now offers editors for vehicle availability, individual prices, and the global price multiplier. The multiplier ranges from **0.1× to 10×**, defaults to **1×**, and can optionally apply to custom prices. All settings are also available in the host's `.cfg` file.
- **Static emplacement control is disabled by default.** Set `AllowStaticEmplacements = true` in the host config to let players operate bunkers, stationary AA, and other armed emplacements.

**Multiplayer compatibility:** This release uses network protocol 19. Update the host and all clients running PlayableVehiclesMod to the same version.

## 1.2.5

- **Ship Damage Control.** Added manual damage control (`H` / ship radial menu) cycling `Off -> Pump -> Repair -> Both (60% speed) -> Off`, with a displacement-scaled DC pool (`1.5×` total displacement), resupply within 300 m of an **Atlas Class** (`Aryx_SupplyShip1`), and HUD timers/pool readout synced to multiplayer clients.
- **Multiplayer ship weapons fix.** Fixed non-host client-driven ships not aiming or firing on the host, synced `TurretMode` (`Engage / Defense / Hold`) in `PvShipInput` (protocol `16`), and prevented `"Target lost"` notifications on the host for client locks.
- **Camera under bridges & roofs.** Fixed third-person camera snapping onto the top of overhead bridges/buildings when driving underneath.
- **Per-base & per-player cooldowns.** Vehicle and ship purchase cooldowns are now tracked per base and per player, and trying to buy at a busy depot keeps the 3D shop open with a notice instead of exiting.
- **Compact missile warnings.** Moved the incoming missile list to the top-right corner (max 5 rows + `+N more`) and unified missile warning audio into a single shared alarm.

## 1.2.4

- **Static emplacements & fortifications.** Control armed static buildings of your faction (stationary AA/SAM turrets, bunkers, pillboxes, etc.) via **F7**, target selection, or the tactical map. Includes manual turret aiming and target lock (with lead and range/reach checks), AI turret modes (**Engage / Defense / Hold**) in the radial menu, full HUD, minimap, and multiplayer sync (protocol `15`).
- **Boscali Summer compatibility.** Added runtime compatibility guards for camera, HUD board, radial menu, and map icon click priority so both mods work together cleanly.

## 1.2.3

- **Field FOBs (Forward Operating Bases).** Supply trucks (`Truck2-M`, `HLT-M`) can now deploy a field FOB from the radial menu (`Deploy FOB`) with ammo supply, camouflage net, and HESCO perimeter. You can buy and sell ground vehicles directly at your FOB or pack it back into a supply truck anytime using **PACK UP FOB** in the FOB purchase menu. Dynamic per-player limit: up to **3 FOBs** when your faction has `<= 3` players, dropping to **1 FOB** per player above 3 players *(this limit may be adjusted in future updates)*.
- **OTB-31 amphibious landing ship deployment.** `OTB-31` (`LandingCraft1`) can now deploy ground vehicles directly onto nearby shore via the radial menu (`Deploy ground vehicle`).
- **Atlas Class Supply Ship (`Aryx_SupplyShip1`) repair & buoyancy.** Friendly supply ships now repair nearby damaged ships and restore buoyancy in addition to rearming.
- **Tactical map & UI.** Added new solid-circle cutout tactical map icons for `GroundDepot`, `LandingShip`, `NavalBase`, and `FOB`, and fixed carrier/airbase map icons staying hidden after leaving the `NAVAL` tab.
- **Camera, optics & vehicle controls.**
  - Added per-ship camera profiles for 22 ships plus structural auto-detection fallback *(note: modded ships not on the supported list may experience camera issues)*.
  - Eliminated horizontal camera rubberbanding on frame-time spikes and fixed `EngineSound` clicking against vanilla `GroundVehicle.Update()`.
  - Scaled optic mouse sensitivity by `tan(FOV/2)` and raised ship optic zoom up to `25x`.
  - Enabled `90mm+` ship main guns in the `B` fire-control menu and fixed turretless missile sight vantage points on ships.
  - Added **Flip vehicle** to the ground vehicle radial menu.
- **Bug fixes & multiplayer sync.**
  - Fixed vanilla ground vehicles (`AFV6`, `LCV25`, `Hexhound`) exploding or failing to deploy parachutes during Tarantula airdrops (`GroundAiDriver` no longer hijacks cargo-mounted or parachuting vehicles).
  - Fixed ship AI turret mode (`Engage` / `Defense` / `Hold`) being ignored on clients (`TurretMode` is now synced in `PvShipInput`, protocol `14`).
  - Fixed towed trailer legs and moving trucks/trailers appearing deployed on other clients in multiplayer.

## 1.2.2

- **Full gamepad support.**
  - **Spawn screen:** switch `AIR / GRD / NVL` with `LB / RB`, cycle bases/depots with the left stick, toggle between bases and already-deployed faction units with `X`, and open the 3D shop or board the selected unit with `A`.
  - **Menus & fire-control panels:** added stick navigation, scrolling, `A` confirm and `B` back to `VanillaWindow` (`B` fire-control panels and fallback purchase windows).
  - **In-vehicle & ship controls:** long-press `Turret Control` acts as `F7` (board/exit), `Gear` triggers `Deploy`, ships now support `Previous Weapon`, and HUD key hints show gamepad bindings when using a controller.
- **Ship radial menu.** `Radial Menu` and `Weapon Wheel` now work at the ship's helm (switch turret modes, open `B` fire control, toggle night vision, leave helm, and select weapon groups with ammo readouts).
- **Supply ship HUD.** Supply ships with a `Rearmer` component now show supply capacity, radius, and nearby friendly ships requesting rearming.
- **Large coastal bases on Ignis and custom maps.** On maps without the fixed naval base list, ship purchasing automatically enables on large coastal airbases (3+ hangars, 500m+ runway, and deep water access).
- **Ship weapon, sight & carrier improvements.** Added support for turretless missile/bomb launchers, moved turretless missile sights to the ship's highest vantage point (radar/mast) and raised gun/SAM turret sights above turret roofs (fixing sights clipping inside modded turrets), skipped destroyed turrets when aiming/firing weapon groups, and respected `Ship.AllowedSteerRate` during carrier flight ops.
- **Fire-control (`B`) & ballistics fixes.** Added `B` fire-control support for `Guided Shell` guns (ships and ground vehicles), fixed MLRS max range in the ballistic solver to match full AI range, removed blocking `Too close` checks in `B` mode, and fixed switching targets on the tactical map in `B` mode.
- **Modded ships compatibility.** Verified compatibility with `Aryx Naval Expansion` (including manual detonation for kamikaze USVs) and `P2082 Team`'s `Expansion '82`.

## 1.2.1 (Pre-release)

- **3D Ship Purchase Menu (`NVL` mode).** Selecting a naval base in `NVL` mode now opens the full 3D selection menu (same UX as ground vehicles) with live 3D previews on the water, generated thumbnails, ship dimensions/armor/weapon stats, `ShipType` tabs, and cycling between available naval bases.
- **Multiplayer support for ships.** Clients can now purchase and take the helm of ships: the host runs ship physics and weapons from client input while turret rotation, ammo, and missile guidance sync back to clients.
- **Grouped ship weapons & sequential missile fire.** Identical turrets and launchers are grouped together in the weapon list. Gun groups fire together, while missile/bomb groups ripple-fire one launcher at a time (by click or every 0.4s when held) instead of launching from all mounts simultaneously.
- **Ship fire-control panel (`B`) & guidance.** Added the `B` fire-control panel for ship missile weapons, SARH guidance/radar status markers, target handoff for guided naval shells, and fallback lead for guns without a ballistic profile.
- **Heading hold.** Ships now hold their current heading automatically when steering input is released.
- **Camera & map fixes.** Fixed ship camera jitter (`RigidbodyInterpolation.Interpolate`), prevented the camera from clipping underwater (`Datum.LocalSeaY` + water raycast filtering), fixed the minimap view cone, and stopped `B`-menu map clicks from hijacking the camera/audio to aircraft.
- **Friendly-fire protection for AI turrets.** Ship AI AA/CIWS turrets in `Engage` and `Defense` modes now check line-of-fire against the ship's own hull and turrets, and self-inflicted damage from a player-controlled ship's own turrets is blocked.

## 1.2.0

- **Playable ships (single player / host only for now).** Take the helm of the game's ships from the spawn screen
  (NAVAL mode) or by clicking one on the map. Sticky throttle with a detent and auto-stop, turrets with engage /
  defence / hold modes, target capture, and ballistic and missile weapons.
- **Ship HUD** built from the same widgets as the ground HUD: compass, speed with throttle and rudder bars, weapon
  list, hull integrity, missile warning, hit direction and the vanilla minimap.
- **Ship status silhouette** rendered from the ship's own 3D model and divided into compartments that reflect damage
  from the ship's parts (detached, critically damaged, flooding).
- **Ship weapons:** aim and fire through the game's ballistic model, long-range gunnery, target lock, and a block on
  firing through your own hull.
- **Ship camera** follows the ship in third person like the ground vehicle camera, and returns to your aircraft on
  exit.
- **Key-bind hints** above the ship speed block, hidden 15 seconds after boarding.

## 1.1.2

- **Towing fixed for the HLT-CRAM and HLT-HEL trailers.** Their nose sits about half a metre lower than on the R9
  Stratolance trailer, so seating them by the saddle height left them 1.1-1.2 m above the ground: they dragged on two
  wheels and barely turned. They now ride on their own wheels with a soft vertical coupling.
- **Parked vehicles really stay parked.** The holding force was computed from a projection that is always
  zero, and the parking branch switched itself off once a vehicle started moving, so vehicles crept on flat ground and
  slid on slopes. Parking now holds up to about 40 degrees, the body is frozen up to 25 degrees like the game freezes
  stationary vehicles, and steeper slopes are left to physics.
- **Destroyed weapons no longer fire.** The game's own check looks only at fire rate, ammo and reload, so a wrecked
  machine gun kept firing; fire is now blocked while the weapon's part is destroyed.
- **Offroad dust is back**, for every vehicle including AI. It came from the game's suspension raycast job, which the
  mod's running gear replaced in 1.1.0.
- **Flatbed cargo:** mod-added containers longer than the bed now fit and overhang to the rear, are seated 0.6 m behind
  the bed front so they no longer clip the cab, and count as payload in the truck's suspension instead of sagging it.
- **Fixed:** a spectator (no faction picked) could board and drive vehicles of either side.

## 1.1.1

- **Support for ground vehicles added by other mods** (tested with Aryx Weapons Pack and MC-260 Chimera): mod-added
  trucks, APCs, artillery and launchers get the same playable treatment — own running gear with ride height matched
  to the game AI, the fire control computer (B), working fold / unfold of vertical-launch launcher arms, and correct
  radar-link behavior for radar-dependent launchers. Compatibility with mods other than these two still needs
  verification.
- **The R9 Stratolance and RAM-45 missiles get their own images** (in the depot purchase panel and in the vehicle
  weapon list) instead of the game's generic missile icon.
- **Fixed**: parked vehicles slowly creeping or sliding on slopes and when standing still (issue #8).
- **Fixed**: LCV45 Recon Truck right-side wheels did not steer.

## 1.1.0

- **Own running gear for vehicles:** wheels and road wheels with suspension (progressive bump stop, separate bump
  and rebound damping, anti-roll bars), tyre grip by surface, Ackermann steering, tracks with pivot turns, engine
  and gearbox from real prototypes. Realistic cannon recoil.
- **New ground camera**, armour zones and internal modules, instant cannon shots for client drivers.
- **Weapon wheel and radial menu in vehicles**, the game's own: hold Weapon Wheel to pick a weapon station (with
  ammo), hold Radial Menu for vehicle actions — exit, deploy / stow (hitch, load), fire control computer, night
  vision. Works with a gamepad, mouse or keys, as set in the game's options.
- **Drive vehicle** in the aircraft radial menu: gets you into the selected vehicle or opens your depot's menu, like F7.
- **Gamepad in the vehicle purchase menu:** left stick picks a vehicle, LB / RB switch tabs, X switches to the next
  depot, A deploys and confirms, B goes back (the game's default gamepad bindings for Move, Throttle, Target Select,
  Fire and Target Cancel).
- **Clearer barrel marker** (where the shell will land): yellow with "BLOCKED 340m" when a hill, tree or building is
  in the way, red with "OUT OF REACH" when the shell won't get there, and the distance to the impact point when you
  aim at the sky.
- **Projectile camera (V):** press once to arm — the next shell, bullet or missile fired from your vehicle takes the
  camera (the first round of a burst), press again to cancel. Shells aren't game objects, so the camera flies the
  same ballistic model the game simulates; missiles are followed for real. The camera returns to the vehicle when the
  projectile's flight ends. While watching, firing and turret aiming by the camera are suppressed; the vehicle HUD
  hides (only a small hint panel with the exit key and missile warnings stay). The camera rides right behind the
  projectile with the view locked to the trajectory (free look is disabled while watching).
- Fixed: while you drove a vehicle, the radial menu still worked on your parked aircraft, so it could eject the
  pilot or shut down the engine.
- **Towing trailers fixed.** Trailers now ride on the same per-wheel suspension and tyre physics as driven wheeled
  vehicles, with a low centre of mass, instead of a single plane under the chassis — no more swaying, tipping over
  or pushing the tractor sideways (jackknifing). The hitch is a damped spring coupling like a real tow ball instead
  of a rigid joint, so trailer tug is absorbed rather than thrown at the tractor. Support legs fold away while the
  trailer is hitched and come back out on unhitching, and trailers can be hitched on factory ramps instead of only
  on perfectly flat ground.
- Fixed: in Free Flight no vehicles could be bought at all. Those missions disable faction donations, and the shop
  treated that as "purchasing disabled", while the game's own aircraft requisition at airbases ignores that flag.
  Buying at your own airbases now follows the aircraft rules; the donation restriction still applies to vehicle
  depots, like the vanilla convoy button.
- Fixed: loaded containers and towed trailers stayed combat-ready — the launcher kept tracking and firing through
  the truck bed and the radar kept spinning its antenna. Cargo and the hitch now stow the load's weapons and radar
  (like a helicopter sling load) and un-stow them when it deploys after unloading / unhitching. The launcher is
  raised back to its firing pose, so a towed SAM trailer no longer stays folded and shoots into the ground.
  Synced to all players in multiplayer.
- **Fifth-wheel hitching.** Trailers now sit on a saddle over the tractor's rear axle like a real semi (was: tow ball
  at the bumper), so the trailer rests on the tractor instead of pushing it sideways.
- **Multiplayer protocol 10: the host and everyone who drives must update together.** The host now steers
  client-driven vehicles' barrels parallel to the driver's camera ray (stabilizer-style aiming), same as the local
  driver - before, remote clients' barrels chased the terrain point and visibly lagged behind the crosshair when
  driving. Server-side rate limits on driver input, deploy, towing and purchase requests, mirroring the game's own
  RPC rate limiting. The stowed state of loaded containers and towed trailers is synced to all players.
- **Host controls:** a master switch `[Server] Enabled` turns all vehicle features off (no entering, buying or
  selling, the GROUND spawn mode is hidden), and `VehicleAccess` now defaults to `OwnVehicles` — players drive the
  vehicles they bought; the host sets `Open` to allow any faction vehicle.

## 1.0.3

- **Multiplayer protocol 6: the host and everyone who drives must update together.**
- **Buy vehicles at your own airbases**, not only at vehicle depots. On the spawn screen in GROUND mode your ground
  airbases are shown and can be selected, F7 works with an airbase selected on the map, and the arrows in the shop
  cycle through airbases and depots. The vehicle appears on free ground near the control tower, away from runways and
  taxiways. Carriers are not purchase points.
- **Sell vehicles you bought.** Bring the vehicle to a friendly depot (within 200 m) or airbase (within 800 m of the
  tower), stop and get out, open the shop there and press SELL VEHICLE: the shop switches to your vehicles at that
  point, the camera shows the selected one, and SELL returns money. You get back the purchase price reduced by hull
  damage and spent ammunition; an undamaged vehicle with full ammo returns the full price.
- **Target lock range** now matches the vehicle's longest-range weapon (at least 10 km), so long-range SAMs can lock
  targets as far as their missiles reach.
- Compatibility with the game update of 2026-10-28 (map marker colours of your own vehicles).

## 1.0.2

- **Multiplayer (protocol 5, host and clients must update together)**: the host now measures each driver's ping and
  places their vehicle ahead by the delivery delay, so AI aims at and hits where the vehicle really is on the
  driver's screen. When the host registers a bullet hit on a client's vehicle, the driver sees the impact effect at
  that spot even if their local copy of the bullet missed.
- **Multiplayer: weapon panel and crosshair for clients.** The host now sends the driver the real state of their
  weapons: rounds loaded, total ammo and reloading. Before, a client saw a full magazine that never emptied, ammo
  draining from the reserve and no reload bar.
- **Multiplayer: clients rearm at bunkers, ammo containers and supply trucks.** The host takes the vehicle's height
  above the ground from the client's own physics, so a stopped client vehicle counts as standing on the ground.
- **Laser point defence** (the Spearhead MBT's secondary laser turret) shoots down incoming missiles on its own, like
  on AI vehicles, until you select its weapon station.

## 1.0.0

First public release.

- **Drive your faction's ground vehicles** in third person: tanks, IFVs, trucks, air defence, artillery and missile
  launchers. Driving uses a port of the game's own AI vehicle physics; turrets aim with the mouse, weapon stations
  switch with the game's weapon keys.
- **Buy vehicles at vehicle depots** at the game's prices, from the map (F7) or from the GROUND mode of the spawn
  screen, with a menu styled like the aircraft selection menu. Nuclear launchers follow the game's escalation and
  rank rules.
- **HUD built from the game's own HUD elements**: compass, speed and range boxes, turret crosshair with reload ring,
  weapon panels, hull integrity, target lock, missile warning with alarms, hit direction, minimap.
- **Artillery and missiles**: fire control computer with target selection on the map, direct and indirect fire,
  ballistic and air-defence missiles with the game's radar link rules.
- **Fits into the campaign**: capture airbases, resupply vehicles with a supply truck for the game's reward, earn
  money and rank for kills, get credit for kills by installations you bought.
- **Towing and cargo**: tow wheeled launchers with a tractor, carry containers on a flatbed truck.
- **Multiplayer**: clients drive without input lag, the host validates their input; the host and everyone who drives
  need the mod (same version). Server option to let players drive only their own vehicles.
- Configurable keys, dead zones, driving model, camera and camera shake in
  `BepInEx\config\PlayableVehicles.cfg`.
