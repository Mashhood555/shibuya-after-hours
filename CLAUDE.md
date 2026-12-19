# Shibuya After Hours — Project & Build Rules
- Engine: Unity 6.6 (URP 3D), pick one input API consistently across all scripts (do not mix), TextMeshPro.
- Never use FindObjectOfType (use FindFirstObjectByType or serialized references). Never spawn sub-agents.
- Always pass component_name when modifying component properties via unity-mcp.
- Keep scripts modular, commented, and focused in Assets/Scripts/.

## Setting & Visual Direction (NO Rain or Storm)
- Clear, crisp midnight Tokyo high-rise gallery: spotless floor-to-ceiling glass overlooking sharp illuminated skyline towers and distant rooftop aviation beacons, dry polished obsidian marble with crisp reflection-probe sheen, warm museum track lights, brushed steel pedestals, and subtle bloom/ACES tonemapping.
- Camera: First-Person, except a temporary third-person pull-out while rolling (TacticalCamera at operator eye height: Standing 1.68m, Crouching 1.08m, CrouchSprinting 1.00m, Prone 0.42m, Rolling dip 0.55m; roll camera ~2.4m back, ~1.35m high, wall-clipped), mouse look, sprint/roll FOV widening, hit-stop, and micro-shake on takedowns, parries, and rolls.

## Player Rig & Locomotion (PlayerController.cs)
- Original tactical operative visual rig: matte charcoal balaclava with procedural white skull-jaw mask texture, dark visor goggles, radio headset, slate plate carrier, knee pads, and visible weapon swap meshes (including hip holster for slot 4).
- Locomotion states: Standing (speed 4.6, noise 3.0, visibility 1.0), Crouching (C toggle, speed 2.6, noise 1.0, visibility 0.55), CrouchSprinting (Crouch + Shift, speed 4.2, noise 2.8, visibility 0.75), Prone (Z toggle, speed 1.35, noise 0.35, visibility 0.25, clears low laser beams and low cover). Standing + Shift sprints (speed 6.8, noise 7.5).
- Action override states: Jump (Space; grounded, noise 2.0, soft landing dip, blocked while Prone or under low cover). Dodging and Rolling (Left Ctrl + move direction; 0.42s duration, 0.28s invulnerability frames, speed 8.4, shoulder-roll animation, noise 2.2, 0.55s cooldown).
- Smoothly interpolate capsule height/center and visual posture; block standing under low overhead cover.

## Weapons & Gadgets (WeaponSystem.cs)
- Keys 1 / 2 / 3 / 4 swap weapons (with matching mesh visibility on the operator):
  1. Carbon Knife (imported cyberpunk knife mesh): 3-hit slash combo; silent instant takedown (E) behind unaware or investigating guards; right-click throws from a pool of 6 (stuck knives are recovered with E, and one regenerates every 12s).
  2. Collapsible Baton: wide arc sweep hitting multiple guards; timed right-click parry opens guards to a counter-strike.
  3. Shattered Crystal Sword: fast, wide 3-hit slash combo; heavy right-click overhead cleave that staggers every guard in front and interrupts alarm calls.
  4. Tactical Pistol: semi-auto raycast sidearm (left-click fire, R reload, V toggle suppressor on/off). Starts with 6 mag / 6 reserve rounds. Suppressed (default): noise radius 2.6, 1-shot disables security cameras and downs unaware guards, 2-shot downs alerted guards. Unsuppressed: noise radius 11.0, 1-shot downs any guard but triggers nearby radio investigation. Brief muzzle flash, tracer line, shell-eject tick, and micro-shake.
- Key Q: throwable metal decoy bolt creating a targeted sound ripple where it lands (8 charges, one regenerates every 4s).

## Art Assets
- Guards: `Assets/Art/GuardModel.fbx` (Humanoid) driven by `Assets/Art/GuardAnimator.controller` (float `Speed`, triggers `Hit`, `KnockOut`) through `GuardVisual.cs` on each guard's `Model` child.
- First-person hands are posed meshes in `Assets/Resources/Hands/`, baked (with the Desert Eagle prefab) by `Tools > Shibuya > Build Imported Viewmodels`.
- Imported weapons are loaded from prefabs in `Assets/Resources/Weapons/` (grip at origin, blade along +Z).

## Guard AI, Security & Heist Loop (GuardAI.cs, SecuritySystem.cs, HeistGameManager.cs)
- Guard states: Patrol -> Investigate -> Chase -> Stunned -> KnockedOut.
- Wall-clipped raycast vision cones (amber Patrol, orange Investigate, crimson Chase). Spotting a KnockedOut guard triggers Investigate. Chasing for >2s radios nearby guards to investigate the player's last known position (render a subtle silhouette marker at last known spot).
- SecuritySystem: 2 sweeping security cameras + 1 interactable Breaker Box (E disables cameras for 12s and emits a noise alert) + laser barrier (crawl under high beams with Prone or disable at terminal).
- Objective: steal the central Kurogane Data Core (hold E) and extract at the green rooftop elevator. End screen grades Ghost, Shadow, or Loud with stats and instant Retry.
