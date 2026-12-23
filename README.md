# Playable Ground Vehicles for Nuclear Option

*Русская версия: [README.ru.md](README.ru.md)*

Nuclear Option has hundreds of vehicles and warships fighting across land and sea, yet you only ever see them from a cockpit. This mod puts you behind the wheel and at the helm: tanks, IFVs, SAM launchers, artillery, supply trucks, tractors, corvettes, frigates, destroyers, carriers and supply ships. Buy a vehicle or ship at one of your faction's depots or airbases and take it straight into the fight, in single player or online.

The goal is for the mod to feel like part of the game. The HUD is assembled from the game's own HUD pieces, prices
come from the game, and kills, base captures and resupply are rewarded by the same rules that apply to pilots.

> This is an unofficial mod. It is not affiliated with the developers of Nuclear Option.

[Installation](#installation) · [Controls](#controls) · [Gameplay mechanics](#gameplay-mechanics) · [Settings](#settings) · [Changelog](CHANGELOG.md)

## Features

- **Ground vehicles** — Drive tanks, IFVs, artillery, air-defense systems and support trucks.
- **Ships** — Take the helm of anything from a landing craft to an aircraft carrier.
- **Handling** — Independent suspension, gearboxes and terrain-dependent grip shape how each vehicle drives.
- **Weapons** — Control turrets, direct artillery fire and launch guided missiles.
- **Damage** — Armour angle and hit location matter. Protect internal modules and manage flooding at sea.
- **Logistics** — Resupply allies, repair vehicles, tow launchers and set up forward bases.
- **Economy** — Buy and sell vehicles and earn rewards for kills and base captures.
- **HUD** — Use sights, missile warnings, a minimap and the game's radial menus.
- **Multiplayer** — Play together with host-controlled access rules, prices and purchase limits.
- **Controls** — Use a keyboard and mouse or a gamepad.

## Installation

The mod targets Nuclear Option 0.35 Cold Front (Unity 6).

1. Install [BepInEx 5 for Windows x64](https://github.com/BepInEx/BepInEx/releases) or the [Nuclear Option BepInEx pack](https://thunderstore.io/c/nuclear-option/p/BepInEx/BepInExPack/). Launch the game once and close it.
2. Download `PlayableVehicles-1.2.7.zip` from [Releases](https://github.com/Rap3/NuclearOption-PlayableVehicles/releases). In Steam, open **Manage → Browse local files**. Copy the archive's `BepInEx` folder into the game directory, merging folders.
3. **Upgrading or using the standalone DLL?** Replace `BepInEx/plugins/PlayableVehicles.dll` with the new file while the game is closed. Keep only one copy under `plugins`, including subfolders. The ZIP already contains the DLL.
4. Load a mission and check for **AIR / GRD / NVL** on the spawn screen. If the buttons are missing, check `BepInEx/LogOutput.log` for plugin startup errors. With the game closed, check `HideManagerGameObject = true` under `[Chainloader]` in `BepInEx/config/BepInEx.cfg`.

Blueprinter and Aryx packs are optional. To use Aryx vehicles, install their required packs and loader separately. This build was checked with Blueprinter 2.2.2.

To uninstall, close the game and remove `BepInEx/plugins/PlayableVehicles.dll`.

## Controls

| Key | Action |
|---|---|
| F7 (or long-press Turret Control on gamepad) | Get in the selected vehicle/ship, or get out |
| F7 with your own depot or airbase selected on the map | Open the vehicle/ship shop |
| W A S D | Throttle, brake and reverse, steering |
| Toggle Engine or radial menu | Toggle ground cruise control. Brake or reverse to disengage |
| Mouse | Look around and aim the turret |
| Fire (LMB) | Fire the selected weapon |
| RMB | Gun sight / ship vantage camera |
| Hold Left Shift | Binoculars. Release to return to the previous view and restore the active sight magnification |
| Mouse wheel | Camera distance in external view, magnification in the sight or binoculars |
| Tab, 1 / 2 / 3 | Switch weapons / ship weapon groups |
| Turret Control (click on ship) | Cycle other turrets' AI mode (Engage / Defense / Hold) |
| Hold Weapon Wheel / hold Radial Menu | Pick a weapon station/group (with ammo) / actions: exit, deploy or stow, turret mode, fire control computer, night vision |
| Target Select / Target Cancel | Lock the target under the reticle / drop the lock |
| X (or Gear on gamepad) | Deploy or stow (artillery outriggers, radar masts); on a tractor, hitch or unhitch a trailer; on a flatbed, load or unload a container |
| B | Fire control computer (deployed artillery, MLRS, missiles, SAMs, Guided Shell guns) |
| V | Projectile camera: press once to arm — the next shell, bullet or missile fired from your vehicle takes the camera (the first round of a burst); press again to cancel. The camera rides right behind the projectile with the view locked to the trajectory (no free look); the vehicle HUD hides while you watch. The camera returns when the projectile's flight ends |
| Spawn screen (gamepad) | `LB / RB` switch `AIR / GRD / NVL`, stick cycles bases or units, `X` toggles deployed units, `A` opens shop or boards |

<details>
<summary><strong>Boarding, targeting and key bindings</strong></summary>

There are three ways to pick a vehicle to get into: press Target Select on it from your aircraft, click it on the
tactical map (M), or simply point the camera at it. When you get out, the camera goes back to your aircraft, or to
the spawn screen if you don't have one.

Fire, target lock, weapon switching and camera controls go through the game's own control settings, so your key
bindings and mouse sensitivity carry over. Gamepads work too: bind a stick to Move Forward/Back and Move Left/Right in
the game's controls menu. The mod's keys are ignored while the chat is open.

</details>

<details>
<summary><strong>Weapon wheel, radial menu and gamepad</strong></summary>

- **Weapon wheel and radial menu**, the game's own: hold Weapon Wheel to pick a weapon station/group, hold Radial
  Menu for vehicle and ship actions — exit, deploy / stow, turret mode, fire control computer, night vision, flip
  overturned ground vehicles, deploy a field FOB (from a supply truck), or deploy ground vehicles onto shore (from an
  `OTB-31` landing ship). The aircraft radial menu gets a Drive Vehicle entry.

- **Full gamepad support**: spawn screen mode/base/unit navigation (`LB/RB`, stick, `X`, `A`), 3D shop and `B`-menu
  navigation, radial menus, long-press `Turret Control` for boarding/exiting, and `Gear` for deploy.

</details>

## Buying vehicles

Your faction's vehicle depots are marked on the tactical map. Select one, or one of your ground airbases, and press
F7. A shop opens that looks like
the aircraft selection screen: vehicles are grouped by type, and each one shows its price, weapons and description.
DEPLOY buys the vehicle and puts you in it right away. If you came in an aircraft, the autopilot keeps it flying
meanwhile. The arrows next to the base name switch between your depots and airbases. At an airbase the vehicle
appears on free ground near the control tower, away from the runways.

No aircraft? Switch the spawn screen to GROUND, pick a depot or an airbase on the map and open the shop with the
button at the bottom of the screen.

<details>
<summary><strong>Map icons, spawn locations and field bases</strong></summary>

**Buy vehicles & ships** at your faction's depots, airbases, naval bases, **FOBs** (deployed in the field by supply trucks),
and **OTB-31 landing ships** (deploying ground vehicles directly onto nearby shore) for the in-game price, and sell
ground vehicles back when you're done. Order from the tactical map without leaving your aircraft, or pick GROUND / NVL
on the spawn screen to start on land or at sea (with 3D previews and automatic deep-water placement at major coastal bases).

![Map icons](docs/map-icons.png)

- **GroundDepot** — ground vehicle depot; spawns vehicles around the depot.
- **LandingShip** — landing ship (`OTB-31`); deploys ground vehicles onto nearby shore.
- **NavalBase** — a coastal base with deep water within 4.5 km. The host searches 0.75–4.5 km from the base centre for at least 10 m of depth, room around the hull and a clear departure path. Occupied spots are skipped. If no spot is free, the purchase is declined without charging the player.
- **FOB** — Forward Operating Base deployed by a supply truck; spawns and sells ground vehicles in the field.
  - Deploy a FOB from a supply truck's radial menu (`Deploy FOB`). You can pack it back up into a supply truck anytime using **PACK UP FOB** in the FOB's purchase menu.
  - Each player can have up to **3 FOBs** when their faction has 3 or fewer players; above 3 players, the limit drops to **1 FOB** per player *(subject to change in future updates)*.

</details>

<details>
<summary><strong>Ownership, purchase cooldowns and unlocks</strong></summary>

A few rules:
- A vehicle you buy belongs to you: you get the reward for anything its guns destroy, even while you're driving
  something else.
- There's a short cooldown after each purchase, between 10 and 25 seconds depending on the vehicle type.
- Nuclear missile launchers unlock under the same escalation and rank rules as nuclear weapons for aircraft.
- If the mission doesn't allow donations to your faction, vehicle depots are closed to you — but you can still buy
  at your own airbases, the same way the game lets you requisition aircraft there.

</details>

<details>
<summary><strong>Selling vehicles and ships</strong></summary>

The counter on **SELL VEHICLE** (GRD) and **SELL SHIP** (NVL) shows the slots used by your
ground vehicles and ships combined. Open the list to see your purchases in the current faction.
Select a grey card to see what prevents a sale. On a controller, use the Gear action to switch
between buying and selling.

Stop and exit the vehicle. Ground vehicles must be within 200 m of a friendly depot, FOB or landing
craft, or 800 m of an airbase tower. Ships must be within 4.5 km of a friendly naval base centre.
Clear the flight deck before selling a carrier. Select **SELL** and confirm the refund. The host
deducts hull damage and spent ammunition from the original price. **BACK** returns to buying.

</details>

## Gameplay mechanics

<details>
<summary><strong>Driving, tyre grip and terrain</strong></summary>

**Drive** in third person. Every ground vehicle rides on its own running gear: wheels or tracks with suspension,
tyre grip by surface, Ackermann steering, pivot turns for tracked vehicles, and an engine and gearbox matched to
the real prototypes. Cannon fire kicks the hull back for real. More speed on roads than off them.

Grip and rolling resistance change gradually as each wheel or track roller crosses onto a different surface.
On snow, tracks retain more grip than tyres. Heavily loaded tyres encounter more rolling resistance.
Player-driven tracks lose speed on loose soil and in deeper snow, especially under load or when spinning.
Snow depth is estimated from the map's snow mask.

Grip responds to the load on each tyre under braking and in turns. Wheels and track rollers extend more
easily into dips while retaining rebound damping after deep compression.

When you drive, individual wheels can spin under power or lock under heavy braking. Ease off the brake
to let the wheels roll and regain steering grip. Wheelspin raises engine revs.

Limited-slip differentials shift torque between axles and across each axle. An airborne wheel can
still spin under power, so lifting two opposite wheels reduces the traction available for climbing.

Wheels and tracks stop kicking up brown dust on snow. Ground vehicles purchased at airbases align to the slope.

</details>

<details>
<summary><strong>Tracks, suspension and hill climbing</strong></summary>

To pivot in place, stop and steer without throttle. The tracks resist sliding downhill as long as grip allows.
Each track can slip independently. A lifted track can keep spinning until it regains contact.

The suspension also checks the track between rollers. Narrow ridges can support the belt,
and sections over a ditch lose their share of the load. Damping is stronger near the ends.
Suspension response varies by chassis. The end dampers control pitching under power and braking.
On landing, each contact takes the closing speed relative to the supporting surface into account.

The suspension resists body roll on slopes and in turns. Opposing bumps under the front and rear
can move the tracks independently. Cross-track load transfer stops wherever one side loses support.

Tracks resist small downhill slips when driving straight across a slope. On steep slopes the vehicle
can still slide. When a track straddles two surfaces, pads with more grip take more of the drive
and braking force. Drive torque fades near the tipping edge, earlier if the hull is rolling quickly
onto one track. The hull can then roll under its own weight.

At speed, steering slows the inner track and transfers some of its power to the outer track.
A locked or airborne inner track cannot supply extra power. Hard braking widens the turn.
Drive torque recovers gradually after sustained track slip.
Turning resistance changes with the surface. The local track textures follow the distance each belt travels.

On climbs the gearbox holds a lower gear if shifting up would cost speed. Torque returns progressively
after each forward shift. Release the throttle on a descent to use engine braking. The gearbox can
downshift as speed falls. Steep slopes may still require braking with the opposite direction key.
At low speed the vehicle holds position while grip allows.

</details>

<details>
<summary><strong>HLT chassis, launcher deployment and Aryx vehicles</strong></summary>

- **HLT CEV, HLT TBM Launcher and HLT Nuclear TBM Launcher** use two steering axles and a six-speed gearbox when their geometry matches the HLT family. Other layouts keep the automatic chassis.

- **Both HLT TBM variants**. Stop and press X or select Deploy in the radial menu. Raising the launcher takes about 10 seconds. Press X again and wait for the launcher and supports to stow before driving. Pressing X during the animation reverses it.

- **Aryx ground vehicles** use the same suspension and traction model as the base vehicles. The Light Munitions Truck uses the four-axle HLT chassis. HAIL and both HSM launchers have five axles with two steering axles. Serval, FRCV and Type-12 CEV use ground contacts measured from their tracks.

</details>

<details>
<summary><strong>Ship controls, turret modes and helm indicators</strong></summary>

**Command ships:** sticky throttle with detent and auto-stop, rudder with automatic heading hold (and carrier turn-rate
limiting during flight ops), grouped turrets/launchers, sequential ripple fire for missile mounts, AI turret modes
(Engage / Defense / Hold with hull friendly-fire protection), and a 3D compartment damage silhouette.

- **SOG** shows speed over ground without vertical heave. **ASTERN** indicates sternway.
- **MANUAL** indicates manual steering, **HOLD** shows the target heading, and **STANDBY** means heading hold is inactive at low speed.
- **THR** shows the throttle command or **AUTO** during auto-stop. **RUD** shows the steering command after limits, in percent. **P** means port (left) and **S** means starboard (right).

</details>

<details>
<summary><strong>Weapons, sights and HUD</strong></summary>

- **Fight** with every weapon: cannons, machine guns, ATGMs, SAMs, VLS missiles and guided shells. Lock targets, and
  the reticle with its reload ring shows where your shot will land. Turrets hold the sight line while moving, and the
  barrel marker warns when terrain blocks the shot (BLOCKED) or the shell won't reach (OUT OF REACH). Turret sights sit
  above turret roofs, and turretless missile launchers view from the ship's highest mast/radar vantage point.

- **Ground vehicle sights** follow the turret horizontally and damp vertical bumps by up to 8 cm. Zoom changes
  smoothly between the sight, binoculars and external view. The camera switches directly between the turret
  and the external viewpoint to avoid travelling through the hull.

- **Missile warnings**, hit direction indicators, friend/foe markers and a minimap.

</details>

<details>
<summary><strong>Armour, ricochets and internal damage</strong></summary>

Hits on vehicles are resolved with a zone-based armour model instead of a single hull pool:

- **Zones.** Front, side, rear, roof and belly each have their own thickness multiplier on top of
  the part's base armour, so facing matters — a tank's front plate shrugs off what its rear cannot.
- **Slopes and ricochets.** Armour is effectively thicker on sloped surfaces (divided by the cosine
  of the impact angle); shots arriving at a shallow angle ricochet off, unless the shell's calibre
  overmatches the plate. Grazing hits always bounce.
- **Internals.** If the round penetrates, the leftover penetrator continues on a ray inside the
  hull: crew, ammo rack, engine, fuel and optics on its path absorb it. Spall sprays a cone behind
  the entry point — the more energy is left, the wider the cone.
- **Consequences.** Two crew members knocked out, or a destroyed ammo rack (50% chance of a
  catastrophic detonation), kills the vehicle. A survivable ammo hit instead halves the ready rack.
  Tracks, sights and external modules take damage from hits that don't penetrate.

Server-side only: damage is computed by the host, clients get the vanilla damage RPCs.

</details>

<details>
<summary><strong>Artillery, missiles and guided shells</strong></summary>

**Artillery, missiles & guided shells.** The `B` fire control computer works out direct or indirect fire for
artillery, MLRS, ballistic missiles, SAMs, `Guided Shell` guns and `90mm+` ship main guns, with target selection on the tactical map.

Deploy the vehicle with X and open the fire control computer with B. A fire control window appears on the right and
the map on the left. Choose a target by clicking it on the map or by locking it, then pick direct or indirect fire.
The window shows the range, elevation and time of flight. Press ENGAGE and the turret lays itself onto the target;
you fire with the normal fire button. CEASE FIRE cancels the mission.

Missile launchers work the same way. Ballistic missiles need a ground target within range. Anti-air missiles need an
air target, and semi-active radar missiles also need a radar nearby: either the vehicle's own or a friendly one
within 300 metres.

</details>

<details>
<summary><strong>Radar links for air defense</strong></summary>

The radar/search network itself is the base game's own mechanics, unchanged by the mod — it just becomes visible
once you can drive the launchers. An anti-air launcher with semi-active missiles looks for a radar within 300 m:
its own radar vehicle, or a **fire control vehicle that itself has a radar within 300 m**. A fire control vehicle on
its own gives no link — it always needs a radar next to it.

A fire control vehicle does more than extend the link: it shares one radar with the whole battery and **hands out
targets between launchers** (each launcher gets its own target instead of everyone shooting the same one), the way
the AI batteries work. So the effective setup is: one radar vehicle + one fire control vehicle + a group of
launchers.

</details>

<details>
<summary><strong>Towing trailers and carrying cargo</strong></summary>

**Towing and cargo**: a tractor can tow wheeled launchers, a flatbed truck can carry containers.

In the base game, emplacements can only be moved by helicopter. The mod lets you move them by road:

- **Trailers** (HLT-CRAM, HLT-HEL). Back a tractor up to the trailer's tow bar and press X. The trailer folds its
  legs away and follows you on its own wheel physics with a damped hitch, like a real tow ball. Press X again to
  unhitch; after a couple of seconds standing still it deploys on its own.
- **Containers** (Radar Container, Boltstrike RAM45 and StratoLance R9 launchers). Stop a flatbed truck next to the
  container and press X to load it. Press X again to drop it on the ground behind the truck.

> Towing works on roads and flat ground. Trailers can still misbehave on steep slopes and bumps, and the hitch may
> break under abuse. If you run into trouble, please report it in
> [Issues](https://github.com/Rap3/NuclearOption-PlayableVehicles/issues).

</details>

<details>
<summary><strong>Base capture, resupply and repairs</strong></summary>

- **Capture bases**: drive onto an enemy or neutral airfield and watch the capture progress.
- **Resupply & repair**: take a supply truck or supply ship (`Rearmer` / `Atlas Class`) to friendly units requesting
  ammo or repairs (including ship buoyancy restoration) and get rewarded for it.

When a vehicle drops below half its ammo, it asks for resupply. Park next to a friendly supply truck or ammo depot
and it will be topped up. An idle AI supply truck may also come to you.

You can drive a supply truck yourself as well. Nearby requests are listed on screen; bring ammo to a vehicle that is
standing still and you get the reward.

</details>

## Multiplayer

Update the host and all modded clients to **1.2.7 (protocol 21)**. Match third-party vehicle packs across the session.

By default the host requires the same PlayableVehicles network protocol from everyone (`[Server] RequireMod = true`).
The host disconnects clients with a different protocol or without a handshake within 20 seconds of authentication.
With `RequireMod = false` the mod allows them to stay, but only clients with a matching handshake can drive
or use the mod's shop. Vehicle behaviour may differ for players without the mod.

The host can open the mod's settings file and turn vehicle control off entirely (`Enabled = false` in the
`[Server]` section) or loosen the rules: `VehicleAccess = Open` lets players get into any vehicle of their
faction instead of only the ones they bought (the default).

## Settings

After the first launch, the file `BepInEx\config\PlayableVehicles.cfg` appears in your game folder.
Every setting has a short description inside the file; here is the full list. Edit the file while the game is closed.
Keys use Unity key names: `F7`, `X`, `UpArrow`, `Keypad5` and so on.

<details>
<summary><strong>Controls — key bindings</strong></summary>

**[Controls]**

| Setting | Default | What it does |
|---|---|---|
| ToggleKey | F7 | Get in the selected vehicle or get out. With your own depot or airbase selected on the map, opens the vehicle shop |
| DeployKey | X | Deploy or stow the vehicle (only while standing still). On a tractor it hitches and unhitches a trailer, on a flatbed it loads and unloads a container |
| FireControlKey | B | Fire control computer for deployed artillery and missile launchers |
| ProjectileCamKey | V | Projectile camera while driving: press once to arm — the next shot from your vehicle takes the camera, press again to cancel |
| ForwardKey, ReverseKey, LeftKey, RightKey | W, S, A, D | Throttle, brake and reverse, steering |
| StickDeadZone | 0.15 | Gamepad stick dead zone for throttle and steering, as a fraction of the stick travel |
| GameViewControls | true | The camera uses the game's own view controls, with its sensitivity and inversion. `false` switches to the mod's own mouse look (sensitivity is set in `[Camera]`) |

</details>

<details>
<summary><strong>Ships — throttle and auto-stop</strong></summary>

**[Ships]**

| Setting | Default | What it does |
|---|---|---|
| ThrottleStick | true | Ship throttle holds where you leave it, like an engine telegraph: the throttle keys move the set throttle and releasing them keeps it, with a detent at 0% (release and press again to reverse). `false`: hold the keys, like ground vehicles |
| AutoStop | true | Hold throttle up and down together until stopped. Interrupting auto-stop returns thrust to zero. Release both keys before giving the next command |

</details>

<details>
<summary><strong>Server — access, prices and limits</strong></summary>

**[Server]** (applies on the host and in single player)

Edit the host configuration file or use the optional ConfigurationManager (F1) for availability and price controls.

| Setting | Default | What it does |
|---|---|---|
| Enabled | true | Master switch. `false` turns the mod's vehicle features off for everyone: no getting into vehicles, no buying or selling, the GROUND spawn mode is hidden |
| VehicleAccess | OwnVehicles | `Open`: players can get into any vehicle of their faction. `OwnVehicles`: only into vehicles they bought. Vehicles a player brought in by helicopter or dropped from an aircraft stay open to the whole faction |
| HostFollowsAccess | true | The VehicleAccess rule also applies to the host. `false` waives ownership for the host within their faction |
| AllowSpectatorNeutralVehicles | false | Allow spectators to drive neutral vehicles |
| AllowStaticEmplacements | false | Allow players to operate static weapons |
| MaxVehiclesPerPlayer | 6 | Combined active purchases, including ships (1–200) |
| UnitBlacklist | empty | Comma-separated unit IDs or names blocked from purchase |
| VehiclePriceOverrides | empty | Custom prices, e.g. `MBT=15M, LightTruck1_AA=500k` |
| VehiclePriceMultiplier | 1 | Purchase price factor from 0.1 to 10 |
| ApplyMultiplierToCustomPrices | false | Apply the factor to overridden prices too |
| PurchaseCooldownLight | 10 | Cooldown after buying a light vehicle (trucks, light vehicles, APCs and IFVs, drones), seconds |
| PurchaseCooldownAirDefense | 15 | Cooldown after buying air defence (AA guns, SAM launchers, radars), seconds |
| PurchaseCooldownTanks | 25 | Cooldown after buying a tank, seconds |
| PurchaseCooldownArtillery | 25 | Cooldown after buying artillery, rocket artillery included, seconds |
| RequireMod | true | Players joining your game must have the mod of the same network version; others are disconnected with a message. The mod replaces the game's vehicles with its own, so a player without it would see different vehicles |
| ZonalArmor | true | Ground vehicles get armor by zone (front, side, rear, roof, belly), hit angle and ricochets, and internal modules (engine, ammo, crew, fuel...) instead of one armor value for the whole vehicle. Applies to AI vehicles too |
| ModAiDriving | true | The mod's own driving model for AI vehicles beyond the physics distance (convoys and off-screen traffic), instead of the game's simplified model |
| AiPhysicsDistance | 1000 | AI vehicles closer than this to any player use the mod's running gear, farther ones the game's cheap driving model. Metres |

</details>

<details>
<summary><strong>Aircraft — autopilot</strong></summary>

**[Aircraft]**

| Setting | Default | What it does |
|---|---|---|
| Autopilot | true | While you're in a vehicle, your aircraft circles where you left it and a helicopter hovers. `false` leaves the controls centred |

</details>

<details>
<summary><strong>Aiming — sights and targeting</strong></summary>

**[Aiming]**

| Setting | Default | What it does |
|---|---|---|
| BallisticComputer | true | The turret allows for shell drop, so the shot lands where the crosshair points. `false`: the barrel points straight at the crosshair and you correct for range yourself using the barrel marker |
| LockAutoTrack | true | The turret tracks a locked target by itself, with lead. `false`: the turret follows the crosshair and the lead point is shown on screen |
| LockScreenRadius | 0.08 | How far from the screen centre Target Select looks for a target, as a fraction of the screen height |

</details>

<details>
<summary><strong>Driving — steering and throttle</strong></summary>

**[Driving]**

| Setting | Default | What it does |
|---|---|---|
| VanillaPhysics | true | Realistic driving: the mod's own chassis — suspension, tyre grip by surface, each vehicle's own acceleration and top speed (vehicles without a custom spec fall back to the game's AI physics). `false` switches to simplified arcade driving |
| TurnRate | 38 | Hull turn rate at full steering, degrees per second. Capped at 57 with realistic physics |
| Acceleration | 14 | Arcade driving only: acceleration and braking, m/s per second |
| ThrottleDeadzone | 0.1 | Gamepad throttle below this fraction counts as zero and the vehicle brakes |
| FullSteeringSpeed | 4 | Wheeled vehicles: speed (m/s) at which steering reaches full strength. Wheeled vehicles can't turn on the spot |
| ReverseSpeedFactor | 0.45 | Reverse speed as a fraction of the vehicle's top speed |

</details>

<details>
<summary><strong>Camera — view and zoom</strong></summary>

**[Camera]**

| Setting | Default | What it does |
|---|---|---|
| MouseSensitivityX, MouseSensitivityY | 2.2, 1.4 | Horizontal and vertical mouse sensitivity. Only used with `GameViewControls = false` |
| MaxDistance | 25 | How far the mouse wheel can pull the camera back, metres |
| SightZoomDefault, SightZoomMax | 4, 12 | Starting and maximum gun sight magnification on ground vehicles |
| BinocularZoom | 2 | Starting magnification each time you raise the binoculars |
| ZoomTau | 0.06 | Zoom response time in seconds. Larger values slow down magnification changes |
| LookTau | 0.05 | External camera turn smoothing in seconds. On ground vehicles, setting this to 0 also disables the fast turn limit |
| CollisionRadius | 0.1 | Radius in metres used to check camera clearance from walls and ceilings |
| MoveInSpeed, MoveOutSpeed | 2, 2 | Camera retraction and return rates in fractions of the requested distance per second. Ground vehicles respect the obstacle limit immediately and wait 60 ms before extending again |
| Tau, AnimTau | 0.07, 0.08 | Ground camera response times in seconds for changes in horizontal velocity and vertical hull motion |
| AimTau | 0.12 | Time in seconds for the ground camera to compensate for sustained climbs and descents |
| ShakeScale | 1 | Camera shake from shots, explosions, impacts, damage, landings and hard braking. Heavier vehicles respond more gradually. 0 disables shake, 2 is the maximum |
| MaxLookUp | 80 | How high you can look above the horizon, degrees. The barrel still can't go past the turret's own limit |

</details>

<details>
<summary><strong>Overlay — HUD and markers</strong></summary>

**[Overlay]**

| Setting | Default | What it does |
|---|---|---|
| ShowOverlay | true | Show the vehicle HUD. Only worth turning off when troubleshooting |
| MinimapLookAhead | 2000 | How many metres ahead of the vehicle the minimap is centred. 0 keeps the vehicle in the middle |
| UnitMarkerScale | 1 | Size of friend/foe markers compared to the aircraft HUD |
| FriendlyIconRange | 500 | Friendly units closer than this get a full icon, further ones a dot, metres |
| EnemyIconRange | 3000 | Enemy units closer than this get a full icon, further ones a small marker, metres |

</details>

## Known issues

- **Multiplayer has had limited testing.** It was tested in a PvE co-op session with a couple of clients. It hasn't
  been tested on dedicated servers or with more players, so desync and other network problems can't be ruled out.
- **Towing is the roughest part left** (see above), especially in multiplayer: for a client, the trailer lags behind
  the tractor by the ping.
- Cannon shots are drawn instantly on the client; machine-gun bursts and missiles are handled by the host, so with
  high ping they go off with a delay.
- Lead on moving targets is only calculated for a locked target.
- Static emplacements don't drive on their own, same as in the base game. You can only control their turret; move
  them by helicopter, tractor or truck.

## Feedback

Found a bug or have an idea? Open an [issue](https://github.com/Rap3/NuclearOption-PlayableVehicles/issues). If
something went wrong in game, attach `BepInEx\LogOutput.log` from your game folder, it helps a lot.

## Credits

- Missile icons (R9 Stratolance, RAM-45) - thanks **EW-25 Medusa**!
- Integration with Weapons Pack, MC-260 Chimera and Naval Expansion by **Aryx**. Their embedded bundles require [Blueprinter](https://github.com/nikkorap/NOBlueprinter-Releases/releases). PlayableVehicles runs without it. After loading a mission, check `BepInEx/config/PlayableVehicles_Units.txt` for the additional ships. Only ship AI controllers that were active before boarding are restored on exit.
- Compatibility with P2082 Team's naval mods (Expansion '82) - thanks **P2082 Team**!
- Ship gameplay (turret modes, throttle detent with auto-stop, naval map UI) was first prototyped as a stand-alone plugin by **Marcel_D'avis** and integrated here - thank you!

## AI assistance

This mod was developed with AI assistance. A significant part of its codebase was written or
refactored by an AI coding agent under the author's direction and review, and AI image generation
was used to create the custom tactical map depot/FOB icons. All 3D models, audio and other
in-game assets come from the game itself.

## Disclaimer

This project is an unofficial community modification and is not affiliated with, sponsored by, or endorsed by
Shockfront Studios Pty Ltd. Original Nuclear Option assets, vehicle designs, audio, and code are Copyright (c) 2026
Shockfront Studios Pty Ltd. All rights reserved. Nuclear Option and Shockfront Studios are trademarks or registered
trademarks of Shockfront Studios Pty Ltd. Original mod content and all other trademarks belong to their respective
owners.

## License

[MIT](LICENSE). Nuclear Option and all its content belong to their respective owners; the mod contains no game files.
