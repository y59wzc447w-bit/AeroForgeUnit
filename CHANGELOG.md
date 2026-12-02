# AeroForge changelog

## v0.6.37 — 2026-12-02 — FLIGHT PHYSICS & FRACTURE PASS

- Reduced standard-engine acceleration to a propeller-aircraft range and raised upgrade-engine limits progressively; aligned the stock Trainer thrust line close to its centre of mass to remove the strong built-in nose-up moment.
- Replaced independent per-wing 3-g caps with one shared 2.4-g aircraft lift budget, reduced post-stall lift and softened pitch/roll/yaw rate commands to prevent the trainer snapping into a vertical climb and then dropping out of the stall.
- Collision damage now resolves the nearest actual deforming collider surface, can identify a module when the fuselage capsule receives the initial contact, and applies damage from normal impact energy.
- Detached modules and fracture shards now inherit the already collision-adjusted point velocity instead of receiving the same collision impulse a second time.
- Welded duplicated mesh-seam vertices in the soft-body solver so local dents do not split apart along hard mesh edges.
- Kept the always-visible desktop **RESET AIRCRAFT** button from v0.6.36.
- Windows PC build only; iPhone and Android builds remain paused.

## v0.6.36 — 2026-12-02 — ALWAYS-VISIBLE AIRCRAFT RESET

- Added a persistent desktop **RESET AIRCRAFT** button at the bottom centre of the flight screen so it remains accessible even when the telemetry panel is taller than its visible area.
- The button uses the existing aircraft respawn routine to rebuild the aircraft at the runway start, clear detached wreckage and reset the test route.
- Kept the mobile respawn control in the flight HUD.
- Windows PC build only; iPhone and Android builds remain paused.

## v0.6.35 — 2026-12-02 — FIX FLIGHT CONTROL INTERLOCK

- Removed the all-or-nothing grounded-wheel lock that disabled aircraft roll and rudder controls while any landing-gear wheel still touched the runway.
- A/D now controls nose-wheel steering during taxi; Q/E remains rudder input. Flight controls blend in by airspeed during the take-off run.
- Engine thrust is now aligned with the aircraft forward axis, independent of individual engine-module rotation.
- Increased standard-engine output and wing lift margin for the stock trainer; strengthened pitch, roll, yaw and ground steering response.
- Windows PC build only; iPhone and Android builds remain paused.

## v0.6.34 — 2026-12-01 — TAKE-OFF & TURNING CONTROL

- Increased standard engine thrust output and take-off lift margin for the stock trainer.
- Added airspeed- and dynamic-pressure-dependent fixed-wing pitch, roll and yaw rate control so A/D and Q/E commands produce a clear aircraft response.
- Improved nose-wheel steering authority and added a bounded ground-yaw steering moment while the landing gear is in contact with the runway.
- Kept rotorcraft differential-thrust control separate from fixed-wing flight controls.
- Windows PC build only; iPhone and Android builds remain paused.

## v0.6.33 — 2026-12-01 — FLIGHT CONTROL & THRUST FIX

- Raised the standard engine acceleration ceiling so the stock twin-engine trainer can use nearly all of its rated thrust during take-off.
- Increased fixed-wing aileron and elevator authority so roll and rotation commands produce a clearer aerodynamic response.
- Added a modest coordinated-rudder mix to bank commands and increased vertical-tail rudder effectiveness for more reliable turns in flight.
- Improved high-speed nose-wheel steering and reduced excessive ground yaw damping for better runway control.
- Windows PC build only; iPhone and Android build workflows remain paused.

## v0.6.32 — 2026-11-30 — PHYSICS OVERHAUL

- Rebuilt fixed-wing aerodynamics around local airflow at each wing and tail module, with angle of attack, lift-curve stall transition, post-stall lift loss, induced drag and profile drag.
- Added a transonic drag rise, airspeed-dependent rotational damping and force-at-position control moments from elevator, aileron and rudder inputs.
- Reworked quadcopter steering around differential rotor thrust at each motor, including pitch / roll mixing, yaw mixing and a gentle self-levelling assist.
- Rebalanced the landing gear suspension, tyre friction, nose-wheel steering fade and braking response.
- Changed aircraft impact damage to use estimated normal collision energy, and made detached modules inherit point velocity and off-centre impact impulse.
- Increased PhysX solver iterations for more stable compound-body and landing-gear contacts.
- Updated public lobby game-version metadata to 0.6.32.
- Temporarily paused automatic iPhone/Xcode and Android APK workflows; their source code and guides remain in the repository.
- Switched the Windows CI and project editor pin back to Unity 2022.3.20f1, the editor used by the last successful Windows release build, avoiding the Extended LTS license gate in 2022.3.72f1.

## v0.6.31 — 2026-11-30 — WINTER EDITION + MOBILE

- Added the Winter Airbase test map with a snow-covered flight range, frozen runway, runway lights, decorated pines, holiday gifts, string lights and festive hangars.
- Added moving snowfall during Winter Airbase flights and a seasonal Winter Flight Fest main-menu entry.
- Added two simultaneous touch joysticks on iPhone and Android: left stick controls pitch / roll; right stick controls yaw / throttle.
- Added touch orbit, tap-to-select and pinch-to-zoom support to the aircraft workshop and free editor.
- Added a compact mobile flight HUD, landscape orientation and a 60 FPS target on mobile devices.
- Upgraded the project to Unity 2022.3.72f1 for iOS UIScene lifecycle support.
- Added iOS Xcode-project export and a macOS GitHub Actions workflow for TestFlight preparation.
- Added ARM64 Android APK build tooling and a GitHub Actions workflow for direct device installation.
- Added mobile build instructions for TestFlight and Android APK testing.
- Updated public lobby game-version metadata to 0.6.31.

## v0.6.30 — 2026-11-30

- Extended the aerodrome collision ground to a 4.5 km footprint and the runway to 1.2 km, with runway markings and edge lights carried along the longer strip; high-speed rollouts no longer leave the world after the original short map boundary.
- Fixed map-selection layout: added spacing between each map button and its description so the text no longer overlaps.
- Reworked experimental-module inventory buttons with compact wrapping labels and flexible widths, removing horizontal overflow in the workshop library and in-flight quickbar.
- Updated public lobby game-version metadata to 0.6.30.

## v0.6.29 — 2026-11-29

- Fixed free-editor mouse input leaking through the left tools, top-right session controls, bottom-right module quickbar and Admin Abuse panel; camera orbit, pan and zoom now ignore UI regions.
- Prevented movement / rotation shortcuts from changing a selected object while its name field is focused.
- Widened the aircraft component library and module inspector to prevent cut-off labels and horizontal overflow.
- Made the test-map selection panel scrollable and taller so the start button remains reachable on shorter displays.
- Repositioned the Admin Abuse panel between the session controls and the lower-right module quickbar; the workshop inspector and quickbar now yield space while it is open.
- Added spacing under update buttons so updater status text no longer collides with the controls.
- Public lobby setup now reports a missing Unity Cloud Project ID directly and includes nested Unity Services errors in the status message.
- Updated public lobby game-version metadata to 0.6.29.

## v0.6.28 — 2026-11-29

- Rebuilt the aircraft workshop as a three-zone editor: component library on the left, unobstructed 3D assembly viewport in the centre, and a live module inspector on the right.
- Added direct click selection of aircraft modules in the 3D viewport, with dedicated position, pitch / yaw / roll, scale, mirror and delete controls.
- Added free workshop camera orbit, pan and zoom controls; the chase camera now returns automatically for flight testing.
- Added a persistent top action bar for loading, saving, returning to the main menu and starting flight tests.
- Integrated available experimental Admin modules into the component library while keeping the in-flight quickbar separate.
- Updated public lobby game-version metadata to 0.6.28.

## v0.6.27 — 2026-11-29

- Fixed a takeoff-roll control bug: aileron roll input is now ignored while any landing-gear wheel still touches the ground; pitch input remains available for rotation once the aircraft has enough speed.
- Nose-wheel steering now fades to 0.15 degrees by 14 m/s instead of retaining a large steering angle into the takeoff run.
- Nose-wheel steering is cleared automatically while airborne, preventing a held Q/E input from causing an abrupt turn on touchdown.
- Ground yaw and sideslip damping now remain active during one-wheel takeoff / landing transitions, not only when two or more wheels are grounded.
- Widened the main landing-gear track for additional resistance to tipping during taxi and landing.
- Updated public lobby game-version metadata to 0.6.27.

## v0.6.26 — 2026-11-29

- Reduced nose-wheel steering from 14 degrees at taxi speed to 0.8 degrees at high speed, preventing small ground inputs from creating severe runway departures.
- Widened the main landing-gear track for improved ground stability and added speed-scaled yaw / sideslip damping only while at least two wheels are grounded.
- Added aerodynamic side force to the vertical tail, improving directional stability in flight without auto-leveling the wings.
- Moved the current throttle percentage next to the speed readout so engine and rotor power changes are visible without scrolling the HUD.
- Clarified throttle hints for both fixed-wing aircraft and rotorcraft; the rotor thrust meter remains distinct from upward rotor support.
- Updated public lobby game-version metadata to 0.6.26.

## v0.6.25 — 2026-11-29

- Replaced unlimited direct pitch / roll torque with bounded angular-rate commands. Releasing controls damps rotation without auto-leveling fixed-wing aircraft, so stalls and loss of control remain physical.
- Added a dedicated rotorcraft attitude controller that holds the quadcopter upright at hover while retaining pilot pitch, roll and yaw inputs.
- Moved the stock Trainer main wing slightly aft of its centre of gravity and raised the pusher engine mounts to align thrust nearer the loaded CG, reducing unwanted nose-up pitch under power.
- Limited total standard / Super / Hyper engine thrust and standard / Super rotor thrust by aircraft mass, keeping upgrades distinct while preventing uncontrolled acceleration.
- Added live HUD readings for actual engine and rotor thrust, separately from the vertical lift provided by wings and rotors.
- Added a precise migration for the previous stock Trainer layout without replacing unrelated eight-module custom aircraft.
- Updated public lobby game-version metadata to 0.6.25.

## v0.6.24 — 2026-11-29

- Increased standard rotor thrust scale from 1.15 to 1.8, giving a four-standard-rotor hybrid craft roughly 1.3x static thrust-to-weight at the latest observed flight-test mass.
- Flight HUD now reports total upward support from wings plus rotor lift, with separate wing and rotor contributions; aircraft weight is taken from the live Rigidbody mass.
- Engine durability now scales with engine output: standard engines retain baseline strength, Super Engines gain about 2x integrity, and Hyper Engines gain up to 3x integrity.
- Collision damage is assigned only to the module collider that actually contacted the surface, preventing the nearest engine from being damaged by an unrelated fuselage or landing-gear contact.
- Added explicit module-detachment diagnostics to the Unity log, including module type, thrust rating, integrity, detachment reason, impact-normal speed and applied damage.

## v0.6.23 — 2026-11-29

- Collision damage now uses velocity and impulse perpendicular to the contact surface, so normal runway rolling and tyre friction no longer count as destructive impacts.
- Soft-body deformation and module break-off receive only the impact-normal impulse; genuine hard landings and crashes still damage the aircraft.
- Recalculate aircraft mass, centre of mass and inertia immediately when a module detaches.
- Increased Trainer lift calibration from 0.15 to 0.25 so the stock aircraft can reach its weight-supporting lift closer to its observed 104 km/h takeoff run.

## v0.6.22 — 2026-11-29

- Added aircraft Rigidbody finite-value checks and recovery to the last safe pose if a crash or force calculation produces NaN/Infinity coordinates or velocity.
- Sanitized atmospheric density inputs so invalid altitude cannot propagate NaN into aerodynamic forces.
- Capped extreme aerodynamic forces and debris drag, and limited runaway linear/angular velocities before they destabilize the simulation.
- Reduced default trainer lift scaling and control torque to avoid excessive lift/roll acceleration at high airspeed.
- Flight HUD lift diagnostic now reports the upward component of wing lift rather than summing signed force magnitudes.

## v0.6.21 — 2026-11-29

- Fixed Windows PowerShell 5.1 updater parsing on non-English Windows locales by ensuring the installer script is UTF-8 with a byte-order mark (BOM).
- The game now re-encodes and verifies the temporary updater script before launching PowerShell, rather than copying ambiguous UTF-8 bytes unchanged.
- Shipped the standalone PowerShell updater with a UTF-8 BOM as an additional compatibility safeguard.
- Updated public lobby game-version metadata to 0.6.21.

## v0.6.20 — 2026-11-29

- Reworked aircraft flight physics around angle-of-attack lift curves, wing stall / post-stall lift loss, induced drag and fuselage parasite drag.
- Removed explicit speed and altitude clamps and runway-only takeoff lift assistance; raised the angular-velocity ceiling and removed per-step angular-rate limiting.
- Removed automatic rotation-rate leveling; aerodynamic damping now depends on dynamic pressure and fades at low airspeed, preserving collision momentum.
- Engine thrust now acts at each engine's actual mounting position, creating physically meaningful off-centre moments.
- Wing forces now use local airflow at each wing, including velocity generated by aircraft rotation.
- Recomputed the aircraft Rigidbody inertia tensor whenever module mass and centre of mass are updated.
- Updated public lobby game-version metadata to 0.6.20.

## v0.6.19 — 2026-11-29

- Hardened the Windows updater launch by invoking the installer through PowerShell EncodedCommand, avoiding command-line quoting problems with install and temporary paths.
- Added a separate PowerShell bootstrap log at %LOCALAPPDATA%\\AeroForge\\Updater-PowerShell.log, capturing output and errors so failed launches and installer stages can be diagnosed.
- Updated public lobby game-version metadata to 0.6.19.

## v0.6.18 — 2026-11-29

- Standardized world gravity at 9.80665 m/s² and increased physics solver iterations for more stable rigidbody contacts.
- Added an altitude-aware standard-atmosphere model so aircraft lift and aerodynamic drag decrease with air density as altitude increases.
- Added quadratic air resistance to detached aircraft modules, breakable props and debris, replacing simplified linear drag on falling props.
- Added air resistance to Admin Abuse meteors and set the low-gravity effect to approximate lunar surface gravity (1.62 m/s²).
- Updated public lobby game-version metadata to 0.6.18.

## v0.6.17 — 2026-11-28

- Improved fixed-wing takeoff: increased aerodynamic lift and added a runway-only lift assist that fades out when the aircraft leaves the landing gear.
- Added live lift-force versus aircraft-weight diagnostics to the flight HUD.
- Broadened the stock Trainer migration check so older eight-module Trainer saves with edited transforms are rebuilt, while other aircraft layouts are preserved.
- Fixed updater self-overwrite risk by launching a temporary copy of the PowerShell installer; the installer can now replace legacy and versioned updater files safely.
- Added a fallback version check through the public VERSION file when the GitHub Releases API rate limit is reached.
- Updated public lobby game-version metadata to 0.6.17.

## v0.6.16 — 2026-11-28

- Rebalanced the stock Trainer around its centre of mass: moved the main wing aft and placed the two engines symmetrically under the wing to prevent a strong nose-up pitching moment during takeoff.
- Automatically rebuilds the exact stock Trainer layout saved by v0.6.14; custom aircraft designs are not migrated.
- Updated public lobby game-version metadata to 0.6.16.


## v0.6.15 — 2026-11-28

- Restored auto-update compatibility for installations that only contain the legacy unversioned PowerShell updater script.
- Added updater diagnostics to %LOCALAPPDATA%\\AeroForge\\Updater.log, including download and installer-launch events.


## v0.6.14 — 2026-11-28

- Improved the default Trainer's takeoff performance with larger wing surfaces and a higher baseline lift coefficient.
- Increased standard engine output slightly and set the default throttle to 100%; the aircraft-wide acceleration limiter still protects high-power builds.
- Reduced aerodynamic drag slightly so the Trainer can accelerate and maintain flying speed more reliably.
- Updated public lobby game-version metadata to 0.6.14.


## v0.6.13 — 2026-11-28

- Fixed the main-menu updater status being hidden after a manual update check.
- Added specific GitHub HTTP / network error messages for release checks and ZIP downloads.
- Fixed Windows administrator-elevation argument quoting in the PowerShell installer.
- Added an updater log at %LOCALAPPDATA%\\AeroForge\\Updater.log and visible error details.
- Updated public lobby game-version metadata to 0.6.13.


## v0.6.12 — 2026-11-28

- Expanded all five generated test maps to 3x their previous horizontal size, increasing playable distances and terrain coverage while preserving runway height and the aircraft spawn point.
- Updated map selection descriptions and public lobby game-version metadata to 0.6.12.


## v0.6.11 — 2026-11-28

- Added smooth keyboard throttle control: hold Left Shift to raise engine / rotor power and Left Ctrl to reduce it down to idle.
- Added a live throttle percentage to the flight HUD and updated the control hints.
- Updated public lobby game-version metadata to 0.6.11.


## v0.6.10 — 2026-11-28

- Reworked aircraft pitch, roll and yaw input into a rotation-rate controller with active damping, keeping W/S responsive on heavier super-engine and hyper-engine builds.
- Scaled control authority with aircraft mass so high-thrust upgrades do not make the aircraft difficult to steer.
- Updated public lobby game-version metadata to 0.6.10.

## v0.6.9 — 2026-11-28

- Added automatic update checks against the latest stable GitHub release on Windows startup.
- Added in-game check / install controls in the main menu, settings and flight HUD.
- Updates are downloaded from the official release ZIP and installed by a separate PowerShell process after the player exits; the game restarts automatically after installation.
- The updater requests administrator permission only if the installation folder is protected and leaves Unity save data untouched.
- Updated public lobby game-version metadata to 0.6.9.

## v0.6.8 — 2026-11-28

- Improved fixed-wing takeoff: stronger baseline engine output and higher default throttle.
- Increased aerodynamic lift and glider launch speed so conventional aircraft can reach flying speed more easily.
- Vertical tail fins are no longer counted as horizontal lifting surfaces; only wings and horizontal tail planes generate lift.
- Updated public lobby game-version metadata to 0.6.8.

## v0.6.7 — 2026-11-28

- Fixed hyper-engine handling: total engine thrust is limited by aircraft mass to preserve controllable acceleration.
- Engine force now acts through the aircraft centre of mass, preventing an off-centre single engine from applying uncontrolled yaw and roll torque.
- Updated public lobby game-version metadata to 0.6.7.

## v0.6.6 — 2026-11-28

- Added functional tricycle landing gear with three WheelColliders, spring-damper suspension and tyre friction.
- Added steerable nose wheel (Q/E), wheel braking (Space), animated wheel meshes, brake discs, hub fasteners and moving suspension struts.
- Aircraft now spawns at the selected map's runway height with the tyres positioned on the surface.
- Ground steering replaces airborne yaw torque while the aircraft is rolling; pitch and roll control engage as speed builds.
- Added a landing-gear contact counter to the flight HUD and updated the multiplayer version metadata.

## v0.6.5 — 2026-11-28

- Replaced the blocky aircraft fuselage with a smoothed procedural shell, cockpit glazing, radome, service hatches, landing gear, wheels and navigation lights.
- Added sculpted airfoil wing and tail meshes with ailerons, rudder hinges and visible rivets.
- Added engine nacelles, intake and exhaust rings, spinner cones and animated three-blade propellers; quadcopter rotors now have motor housings and twin blades.
- Added battery cell caps, retaining straps, terminals and cables, plus a camera lens, gimbal and housing screws.
- Added subtle procedural paint, brushed-aluminium and rubber textures with more realistic metallic and gloss values.
- Applied detailed models and textured finishes to inventory items placed in the world.

## v0.6.4 — 2026-11-28

- Reworked aircraft physics around one compound Rigidbody for the complete assembled craft; wings, engines, rotors and payload no longer run as separately jointed rigidbodies.
- Attached modules now become independent rigidbodies only when torn off, preserving detached-part debris physics while avoiding unstable joint-based flight.
- Aircraft mass and center of mass are calculated from the fuselage and all attached modules.
- Removed the temporary per-module joint movement path from workshop transform editing.

## v0.6.3 — 2026-11-28

- Fixed aircraft lift limits to use the combined rigidbody mass of the fuselage and all attached modules.
- Increased fixed-wing lift and engine thrust, and reduced aerodynamic drag so the trainer can accelerate to takeoff speed.
- Increased quadcopter rotor thrust so a standard four-rotor build can climb under its own power.
- Added an initial forward launch for unpowered gliders so they have enough airspeed to generate lift.
- Corrected pitch controls: W raises the nose and S lowers it.
- New aircraft sessions now start with a flyable Trainer blueprint by default; a saved non-empty aircraft is restored instead.
- Updated public lobby game-version metadata to 0.6.3.

## v0.6.2 — 2026-11-28

- Added a return-to-main-menu control in the aircraft workshop, flight HUD and free editor.
- Returning to the menu cleans up the generated map, aircraft, editor objects and debris; an active multiplayer session is disconnected.
- Added full aircraft respawn: rebuilds the intact fuselage and restores every module that was still attached, while removing detached wreckage.
- Craft saves now preserve each module's rotation.
- Added world placement for admin inventory items: choose an item, aim at a surface or open-space point, and click to place a physical breakable prop.
- World placement is available in the aircraft workshop, during flight and in the free editor. In multiplayer, placed admin props remain local because physics replication is not implemented yet.
- Updated public lobby game-version metadata to 0.6.2.

## v0.6.1 — 2026-11-28

- Added the Closed Road map inspired by the supplied motorcycle POV reference.
- Built a long two-lane asphalt road with edge lines, dashed centre markings, raised curbs and segmented sidewalks.
- Added roadside wire fences, repeating streetlights, trees, detached houses and garden structures.
- Added a roadworks slalom with orange traffic cones, warning signs and blue water-filled safety barriers.
- Added five timed road checkpoints and a low, wide-angle chase camera on this map.
- Updated public lobby game-version metadata to 0.6.1.

## v0.6.0 — 2026-11-28

- Added four procedural flight test maps: Airport, Desert, Canyon and City.
- Added ramps, hangars, buildings, canyon walls, runway markers and colored checkpoint gates with physical colliders.
- Added five sequential checkpoints per map and a timed route-completion HUD.
- Added a map selection screen before entering the aircraft workshop.
- Updated public lobby game-version metadata to 0.6.0.

 AeroForge changelog

## v0.5.0 — 2026-11-28

- Rebuilt the aircraft workshop panel with module selection, fine position adjustments, rotation, scaling, mirrored parts and module deletion.
- Added Trainer, Quadcopter and Glider starter blueprints.
- Added total aircraft mass and estimated center-of-mass readouts.
- Saved designs now keep adjusted module transforms through the expanded workshop controls.
- Updated public lobby game-version metadata to 0.5.0.

 AeroForge changelog

## v0.4.0 — 2026-11-28

- Added separate rigidbodies for aircraft modules, connected to the fuselage by breakable FixedJoints.
- Collision damage now weakens structural joint force and torque limits; critically damaged wings, engines, rotors, batteries and tail sections can detach as independent physics objects.
- Detached modules inherit aircraft point velocity and angular velocity, then continue colliding, deforming and breaking as debris.
- Flight input, propulsion and lift now use only attached modules; resetting the aircraft returns still-attached modules to their assembly positions.
- Design saving and clearing now track attached modules separately from detached debris.
- Bumped the multiplayer protocol to 4 and public lobby version to 0.4.0. Aircraft physics and structural damage are still local and are not replicated between clients.

 AeroForge changelog

## v0.3.9 — 2026-11-28

- Improved Soft Body by tessellating simple meshes so collision dents are local and clearly visible instead of only moving a few corner vertices.
- Added convex MeshCollider deformation and periodic PhysX recooking for eligible dynamic meshes (up to Unity's 255-triangle convex limit).
- Aircraft fuselage, nose, modules and rotor blades now keep their primitive collision shapes or use deformable convex mesh collision where supported.
- Increased impact response and permanent dent strength for a more visible soft-body effect.
- Updated public lobby game-version metadata to 0.3.9.

## v0.3.8 — 2026-11-28

- Added a spring-mass Soft Body surface solver for aircraft modules, fuselage, nose, rotor blades and Creative Editor props.
- Collision impulses now deform nearby mesh nodes; edge springs and elastic damping create visible flex and rebound, while hard impacts can leave permanent dents.
- Integrated Soft Body deformation with existing prop damage and breakage.
- Added local soft-body deformation to aircraft collision handling; multiplayer object deformation is not yet replicated between clients.
- Updated public lobby game-version metadata to 0.3.8.

 AeroForge changelog

## v0.3.7 — 2026-11-28

- Reduced aircraft maximum speed to 250 km/h and maximum angular velocity; increased rotational damping.
- Capped lift per lifting surface so wing forces cannot accelerate the aircraft to extreme altitudes.
- Added a 20 km upper flight-world safety boundary.
- Updated public lobby game-version metadata to 0.3.7.

## v0.3.6 — 2026-11-28

- Tuned aircraft physics: reduced engine and rotor thrust, lowered lift scaling, increased aerodynamic / angular damping, and capped top speed and rotation to prevent extreme acceleration and uncontrolled spinning.
- Fixed the magenta sky fallback by using a stable solid-color camera background when the optional custom skybox shader cannot be rendered.
- Reused the existing scene camera and directional light instead of creating duplicates; disabled extra cameras and audio listeners to remove duplicate-listener warnings.
- Updated public lobby game-version metadata to 0.3.6.

## v0.3.5 — 2026-11-27

- Fixed the F8 Admin Abuse permission gate so promoted ADMIN players can execute chaos commands; the server still validates their rank.
- Kept rank promotion / demotion and limited-item distribution restricted to the room owner.
- Updated public lobby game-version metadata to 0.3.5.

## v0.3.4 — 2026-11-27

- Added networked player ranks: room creator is automatically OWNER / ADMIN, and players promoted by the owner receive ADMIN.
- Added owner-only player management to F8: assign or remove admin rank and grant limited aircraft items directly to a selected player.
- Admin-ranked players can use Admin Abuse chaos commands; only the room owner can promote/demote players or distribute limited items.
- Added overhead rank labels and server-authoritative role / item grant validation.
- Bumped the multiplayer protocol to reject incompatible earlier builds and updated lobby metadata to 0.3.4.

## v0.3.3 — 2026-11-27

- Added persistent Admin Abuse inventory items: Super Engine, Hyper Engine, Titan Wing and Super Rotor.
- Added item grants to the F8 Admin Abuse panel and an aircraft-constructor quickbar to install owned items.
- Admin parts use stronger propulsion / lift values, distinct visual materials and retain their upgraded stats and appearance when saving and loading a craft design.
- Updated public lobby game-version metadata to 0.3.3.

## v0.3.2 — 2026-11-27

- Added an F8 Admin Abuse panel for chaotic sandbox actions: area explosions, meteor strikes, low gravity, launching players and props, turbo movement, and giant pilot visuals.
- Admin tools are available offline and restricted to the multiplayer host; the server validates admin RPC requests before broadcasting effects to all clients.
- Updated public lobby game-version metadata to 0.3.2.

## v0.3.1 — 2026-11-27

- Fixed the Windows build compile error in the Performance graphics preset: use the Unity 2022.3 enum value `ShadowQuality.HardOnly` instead of the unavailable `ShadowQuality.Hard`.
- Updated public lobby game-version metadata to 0.3.1.

## v0.3.0 — 2026-11-27

- Added Ultra / High / Performance graphics presets with saved user preference.
- Added 2x/4x/8x anti-aliasing, anisotropic filtering, soft cascade shadows, HDR output and longer shadow distance on supported PCs.
- Added a custom atmospheric sky gradient, improved ambient lighting and cinematic bloom / color grading for the built-in render pipeline.
- Added procedural grass and asphalt surface textures with mipmaps and anisotropic filtering.
- Added emissive runway edge markers and approach lights.
- Redesigned the main menu, graphics settings screen, aircraft constructor HUD and free-editor panel with a consistent AeroForge visual style.
- Updated the public lobby game-version metadata to 0.3.

## v0.2.0 — 2026-11-27

- Fixed runtime materials: aircraft, runway, editor primitives and multiplayer visuals now use a bundled material from Resources.
- Added a dedicated Built-in Render Pipeline shader asset so the runtime material is included in Windows builds.
- Fixed undefined GUI styles in the public lobby list that previously stopped Unity compilation.
- Kept the multiplayer back button visible at the top of the lobby browser.
- Added a single VERSION file shared by the Windows player and GitHub Release workflow.
- Windows player now receives its bundle version from VERSION.
