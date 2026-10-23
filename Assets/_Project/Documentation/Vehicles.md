# CyberShooter vehicle prototype

## Current implementation

`Assets/_Project/Scripts/Vehicles/ControllableVehicle.cs` defines the small shared interface for a single-driver vehicle. `MotorcycleVehicleController` implements that contract and owns the motorcycle-specific suspension, balance, steering, acceleration, braking, visual wheel motion, mounting, and dismounting behavior.

`Assets/_Project/Prefabs/Vehicles/PF_Motorcycle_Prototype.prefab` is a self-contained placeholder model. Its root has one Rigidbody and one frame BoxCollider; visual meshes intentionally have no colliders. The front and rear wheel contacts are raycast suspension points, which avoids dependency on a particular model rig and keeps the physics separate from the swappable `VisualRoot`.

The default tuning is an arcade-oriented starting point, not a claim of physically accurate motorcycle dynamics. Spring forces support each wheel independently, measured vertically in world space so the bike stays supported while leaned. Balance uses a cascade controller (angle error drives a target roll rate, rate error drives torque) plus a small anti-windup integral, so the lean target is reached symmetrically and returns exactly to zero when steering is released. The bike banks up to 30 degrees into a corner; the yaw rate is capped so the requested turn never demands more lean than the maximum. Pitch is controlled the same way: hard throttle from low speed pops an automatic wheelie (about 10 degrees), holding Shift raises the nose up to 34 degrees, and the rear-wheel handbrake cuts lateral grip to allow controlled slides. The system does not implement damage, audio, or an authored rider pose.

## Controls and player integration

- Approach the bike and press **E** to mount; the existing `Player/Interact` Input Action is used when available.
- **W/S** or the existing `Player/Move` action accelerate, brake, and reverse.
- **A/D** steer, **Space** applies the rear handbrake (drift), **Shift** pulls a manual wheelie, and **E** dismounts only when stopped and a clear capsule-sized exit location is available.
- The gamepad uses `Player/Move` and `Player/Interact`; the right trigger accelerates, the left trigger is the rear handbrake, and the right shoulder pulls the wheelie.

While mounted, the player's CharacterController, PlayerMotor, shooting/combat/aim/weapon/grenade behaviors are suspended and their enabled state is restored on exit. The Animator is not replaced or disabled; a purpose-built riding animation is still needed. The existing third-person camera target and offset are temporarily changed and restored.

The controller also exposes `SetControlInput` and `ClearControlInputOverride` for future AI or scripted control. The override is accepted only while a driver is mounted.

## Placement and validation

The prototype instance is placed near the Bootstrap world-entry point in `R01_Terrain`; it does not change `SampleScene` or the world-sector/streaming architecture. To validate the serialized prefab wiring and region placement in the Unity Editor, run **CyberShooter > Vehicles > Validate Motorcycle Prototype**.

Play through `00_Bootstrap` to load the region and use the interaction prompt. The project's normal startup path spawns the player within interaction range. If testing `R01_Terrain` alone, add a Player instance nearby first.

## Custom model integration

The imported Ducati model was removed from the project for licensing reasons; the placeholder prototype is the current vehicle. To use an authored model, replace only the `VisualRoot` contents. Keep the Rigidbody, frame collider, controller, and reference transforms owned by the vehicle prefab. Adjust the wheel radii/contact transforms and rider seat/exit/camera anchors to the imported model's scale and axes. Model requirements: Unity meters, local forward `+Z`, up `+Y`, identifiable front/rear wheel pivots, and no colliders on decorative meshes unless they are intentionally part of the vehicle collision model.

The current rider remains in its existing Animator state; no motorcycle rig or riding clips were available during this implementation. Bind hands/feet/body to the seat and controls with a suitable rig/animation when those assets are ready.

## Verification and known limits

Handling was verified with a headless physics harness: the prefab is instantiated over a plane, `Physics.simulationMode` is set to Script, `FixedUpdate` is invoked and `Physics.Simulate(0.02)` is stepped, so results do not depend on editor focus. Measured at 55-79 km/h: lean reaches 31.8 degrees left and 31.7 right against a 30 degree target, crosses zero in 0.4 s and returns to 0.0 within 0.6 s after releasing the steering; automatic wheelie peaks at 11 degrees, the manual wheelie holds 31-34 degrees, the handbrake slide reaches 28 degrees of slip, and braking stops the bike from 55 km/h in 1.2 s. A bike dropped at 80 degrees self-rights in about 1.5 s. Slow turns at 16 km/h stay near vertical.

The Editor validation menu checks serialized references and region placement; it does not replace a driving test. Terrain traversal and the rider pose still need a focused Play Mode session, since the editor freezes the player loop while unfocused.

No existing EditMode tests were discovered by the Unity Test Runner. `SampleScene` remains unchanged. The only authored scene change is the motorcycle prefab instance in `R01_Terrain`.
