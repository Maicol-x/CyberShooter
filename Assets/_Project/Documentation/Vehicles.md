# CyberShooter vehicle prototype

## Current implementation

`Assets/_Project/Scripts/Vehicles/ControllableVehicle.cs` defines the small shared interface for a single-driver vehicle. `MotorcycleVehicleController` implements that contract and owns the motorcycle-specific suspension, balance, steering, acceleration, braking, visual wheel motion, mounting, and dismounting behavior.

`Assets/_Project/Prefabs/Vehicles/PF_Motorcycle_Prototype.prefab` is a self-contained placeholder model. Its root has one Rigidbody and one frame BoxCollider; visual meshes intentionally have no colliders. The front and rear wheel contacts are raycast suspension points, which avoids dependency on a particular model rig and keeps the physics separate from the swappable `VisualRoot`.

The default tuning is an arcade-oriented starting point, not a claim of physically accurate motorcycle dynamics. Spring forces support each wheel independently; upright assistance corrects only tilt relative to the sampled ground normal, leaving steering yaw free, and caps its angular acceleration. The visible chassis banks at most 10 degrees, begins leaning above 3 m/s, and reaches that cap at 14 m/s. Its lean is derived from current steering and is smoothly returned to neutral when steering is released. The system does not yet implement wheelie/stoppie behavior, damage, audio, or an authored rider pose.

## Controls and player integration

- Approach the bike and press **E** to mount; the existing `Player/Interact` Input Action is used when available.
- **W/S** or the existing `Player/Move` action accelerate, brake, and reverse.
- **A/D** steer, **Space** applies the hard brake, and **E** dismounts only when stopped and a clear capsule-sized exit location is available.
- The gamepad uses `Player/Move` and `Player/Interact`; the right trigger accelerates and left trigger hard-brakes.

While mounted, the player's CharacterController, PlayerMotor, shooting/combat/aim/weapon/grenade behaviors are suspended and their enabled state is restored on exit. The Animator is not replaced or disabled; a purpose-built riding animation is still needed. The existing third-person camera target and offset are temporarily changed and restored.

The controller also exposes `SetControlInput` and `ClearControlInputOverride` for future AI or scripted control. The override is accepted only while a driver is mounted.

## Placement and validation

The prototype instance is placed near the Bootstrap world-entry point in `R01_Terrain`; it does not change `SampleScene` or the world-sector/streaming architecture. To validate the serialized prefab wiring and region placement in the Unity Editor, run **CyberShooter > Vehicles > Validate Motorcycle Prototype**.

Play through `00_Bootstrap` to load the region and use the interaction prompt. The project's normal startup path spawns the player within interaction range. If testing `R01_Terrain` alone, add a Player instance nearby first.

## Ducati Panigale V4 integration

Replace only the `VisualRoot` contents. Keep the Rigidbody, frame collider, controller, and reference transforms owned by the vehicle prefab. Adjust the wheel radii/contact transforms and rider seat/exit/camera anchors to the imported model's scale and axes. Model requirements: Unity meters, local forward `+Z`, up `+Y`, identifiable front/rear wheel pivots, and no colliders on decorative meshes unless they are intentionally part of the vehicle collision model.

The current rider remains in its existing Animator state; no motorcycle rig or riding clips were available during this implementation. Bind hands/feet/body to the seat and controls with a suitable rig/animation when those assets are ready.

## Verification and known limits

The Unity MCP connection was available for inspecting the project, input asset, player prefab, active bootstrap scene, and loaded R01 terrain. It stopped responding when Play Mode was entered, and the Unity Editor process was no longer running afterward. Thus a real Play Mode drive, ride animation, and terrain traversal have not been verified here. The Editor validation menu checks serialized references and region placement; it does not replace a driving test.

No existing EditMode tests were discovered by the Unity Test Runner. `SampleScene` remains unchanged. The only authored scene change is the motorcycle prefab instance in `R01_Terrain`.
