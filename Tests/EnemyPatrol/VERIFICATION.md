# Enemy patrol verification — 2026-11-12

Executed using Unity 6000.3.24f1 in batch mode against this project after the Editor was closed.

## Fixed

- Moved `NavMeshPath` construction from a MonoBehaviour field initializer to `Start`. Unity rejected the old initializer during component creation/deserialization.
- Replaced diagonal corner corridor joins with axis-aligned room entrances and open elbow junctions. Routes to room 10 use outer lanes so room 9's walls do not disconnect them.
- Rebuilt and saved the complete test scene and baked NavMesh.

## Results

- `ENEMY_PATROL_VERIFY_PASS checks=111`: all configured ordinary walking connections have complete NavMesh paths, all room centers resolve correctly, all five vent exits are on NavMesh in their destination rooms, waits match the supplied table, and zero-weight visual adjacency is preserved.
- `ENEMY_PLAY_VERIFY_PASS`: actual advancing Play Mode frames verified patrol movement/arrival, visible-player chase, loss of target and last-seen movement, recovery to room point, capture callback and player state, return to spawn, all five vent routes, suspended room/navigation state while inside a vent, no capture during vent transit, and terminal departure. Completed after 77,598 engine frames.
- The Play Mode fixture temporarily forces routes/waits and moves the target to exercise deterministic scenarios; those runtime arrangements are not saved into the scene.

Logs from this run: `outputs/EnemyAICheck/play1.log` (local generated output, ignored by Git).

## Repeat

With this project closed in other Unity instances:

```powershell
& 'C:/Program Files/Unity/Hub/Editor/6000.3.24f1/Editor/Unity.exe' -batchmode -nographics -projectPath 'C:/Users/user/Documents/GitHub/The-Dysfunctional-Asylum' -executeMethod Asylum.Enemies.Editor.EnemyPatrolPlayVerification.Run -logFile 'C:/Users/user/Documents/GitHub/The-Dysfunctional-Asylum/outputs/EnemyAICheck/play-verification.log'
```

Do not add `-quit`: the fixture enters Play Mode and exits Unity itself with success/failure status. It rebuilds the dedicated test scene before exercising it.

## Scope

This verifies the local AI fixture, not Photon Fusion synchronization, headset input, animation, or final-level geometry. XR runtime initialization emitted unavailable-runtime diagnostics on the machine without an active headset; the non-XR AI scenarios completed successfully.

## Grounded-player chase regression (follow-up)

The previous fixture observed Chase only briefly and manually enlarged captureDistance. It did not cover the playable CharacterController's grounded skin-width position.

- Reproduced before the fix: `chase-before.log` failed at stage 2, with the enemy back in Waiting instead of sustained Chase.
- Fixed EnemyTarget.NavigationPosition to use an explicit navigation anchor or the character's feet, while retaining a separate sight point for visibility. Chase destinations and capture distance now use that ground position. Capture origin also accounts for the enemy agent's baseOffset.
- Set the demo's foot-rooted agent baseOffset explicitly to zero; Unity had assigned 1 automatically when the agent was added to the capsule.
- Strengthened the fixture: settle the player through CharacterController.Move, require sustained Chase plus actual movement toward the player, and keep the default captureDistance of 1.
- After the fix: `outputs/EnemyAICheck/chase-after.log` contains `ENEMY_PATROL_VERIFY_PASS checks=111` and `ENEMY_PLAY_VERIFY_PASS ... frames=40021`, including default-distance capture and all five vent routes.

## Freddy AI and action extension — 2026-11-26

Unity batch Play Mode run: `outputs/FreddyAI/play.log`.

- Freddy humanoid model/avatar and existing move/attack controller resolved; prefab built without player controller or CharacterController.
- 111 navigation/room graph checks passed.
- Patrol, sustained grounded-player chase, last-seen recovery, capture, Attack action pause, return to spawn, all five vent routes, and departure passed.
- Added a fresh action component during the run, without changing the enum: completed normally, cancelled once (duplicate cancellation rejected), cancelled on brain disable, and resumed correctly on re-enable.
- Starting Attack while traversing a vent was rejected.
- `FREDDY_CUSTOM_ACTION_VERIFY_PASS` and `ENEMY_PLAY_VERIFY_PASS` recorded after 32,131 advancing engine frames.

The test validates animation references/parameters and disabled root motion; it does not assert rendered pose quality, final attack damage presentation, or multiplayer synchronization.

## Noise and search — 2026-11-26

Unity Play Mode checks:

- `outputs/NoiseAI/play5.log`: `NOISE_PLAY_VERIFY_PASS`, 3,750 advancing frames. Verified moving wheelchair/scooter radii (1m/5m), outside-radius exclusion, hearing through a wall, nearest audible source and source switching, visual priority, actual stop-to-silence, LastHeard navigation and memory, stationary randomized 3-5 second search, both left/right scan directions, hearing interruption, visual reacquisition during the natural scan, and vent immunity.
- `outputs/NoiseAI/regression.log`: 111 navigation checks plus full Freddy regression and custom-action lifecycle passed, including `ENEMY_SPAWN_TELEPORT_VERIFY_PASS`; 32,119 advancing frames.
- Search initially drifted after stopping the agent; clearing agent velocity on entering Searching fixed the stationary-search regression.
- Test-only occlusion geometry is disabled before navigation assertions (it was not part of the baked fixture); arrival is checked against the NavMesh projection and configured arrival tolerance.
- Full project Unity compilation includes the PlayerInfo bridge. MultiModePlayer now persists movement-noise and target components; its replicated transport mode selects wheelchair versus scooter at runtime. Multi-client Fusion authority/transport was not exercised in this local AI fixture.

Repeat the noise scenario with executeMethod `Asylum.Enemies.Editor.EnemyNoisePlayVerification.Run` and no `-quit` flag. Repeat the generic/Freddy regression with `Asylum.Enemies.Editor.EnemyNoisePlayVerification.RunRegression`. Both require the project to be closed in other Editor instances and exit Unity automatically on completion/failure.

## Rock trap room death/respawn — 2026-11-26

Unity batch Play Mode: `outputs/RockRoom/play.log` recorded `ROCK_ROOM_VERIFY_PASS`.

Verified a real timeout/update-driven fall against two AI monsters in room 2 plus an excluded monster in room 3. Both room victims received exactly one death and one respawn callback, returned directly to spawn, and a running Attack action was cancelled. Landing and cooldown remained intact. A second armed trap exercised the collision-entry handler (delivered directly by the test fixture) and duplicate-entry exclusion. Unassigned room 0 performed no room kills. The generic navigation fixture also passed its 111 checks.

The NetworkRockFall authority branch is connected to the same tested room effect; multi-peer Fusion replication was not simulated by this local fixture.

## MainScene patrol network and independent vent portals — 2026-12-07

- Unity 6000.3.24f1 batch Editor: `outputs/MainScenePathing/configure.log` recorded `MAIN_SCENE_PATHING_VERIFY_PASS checks=124`. All 15 points have the agreed waiting values; ordinary points and vent entrances resolve to their correct rooms. All authored walking connections, including zero-weight adjacency, have complete NavMesh paths. Every vent exit lies on the exit room's NavMesh and can navigate onward to that room's patrol point.
- `outputs/MainScenePathing/play2.log` recorded `MAIN_SCENE_PLAY_VERIFY_PASS pipes=5 colliderTransfers=15`. A real Rigidbody/capsule probe on the Player layer entered the main-map triggers, transferred to the original tube arrivals, transferred from tube ends to the specified exit rooms, and returned from tube entrances to safe main-map return landings. All 15 trigger-driven transfers passed.
- A temporary Enemy-layer NavMeshAgent/EnemyPatrolBrain walked from each entry room to its vent, entered Vent, traversed the independently placed corridor and returned to the correct exit room with an enabled agent on the NavMesh. Tested mappings: 11/Vent4: 1→5, 12/Vent0: 2→7, 13/Vent2: 7→10, 14/Vent3: 9→10, 15/Vent1: 6→10. Vent3 includes upper/lower platform waypoints.
- The first physics probe used Default layer and was correctly excluded by the existing prefab's allowedLayers mask. The final run uses the project's Player/Enemy layers; the original layer restrictions are retained.
- `outputs/MainScenePathing/reload.log` repeated all 124 checks after reopening the saved scene and recorded `MAIN_EXISTING_TUBE_POSES_PRESERVED count=10`, comparing the original tube portals and their arrival children against the initial scene inspection.
- Tests used the saved MainScene geometry and navigation data. Non-map scene roots were disabled only in the unsaved test session; no temporary test actors or disabled gameplay roots were saved. This verifies local AI and physics-trigger teleport behavior, not multi-client Fusion or headset presentation.
- Temporary setup/verification scripts were removed after verification; scene data and configuration notes remain in `Assets/Scenes/MainScenePathingData`.

## Temporary Editor enemy test spawner — 2026-12-08

Unity 6000.3.24f1 batch Play Mode: `outputs/EnemyTestSpawner/final-play.log` recorded `ENEMY_TEST_SPAWNER_VERIFY_PASS types=2 initialCount=3 rebuiltCount=1 movement=true cleanup=true`.

- MainScene saves one `Temporary Enemy Test Spawner` with EditorOnly tag, the scene patrol network and a default group of one Freddy at point 1. Existing scene objects were unchanged, except the root list gained this object; no test actors were saved.
- Tested simultaneous spawning of two Freddy prefabs with overrides plus one different, inactive generic-AI template using its own defaults and point 3. All three initialized on the correct NavMesh and actually patrolled. Disabled groups and count 0 were excluded.
- Confirmed settings were applied before Brain.Start: sampled NavMeshAgent speed reflects the overridden walkSpeed and AI level. Vision, vent speed, prefab-default preservation and explicit spawn points also passed.
- During Play, changed count to 1, spawn point to 4 and movement/difficulty settings, then invoked Respawn Test Enemies. Old instances immediately stopped, were destroyed, and the new instance initialized with the revised room and sampled speed.
- Clear, rebuilding after Clear, disabling the component and disabling the entire test object all cleaned up owned test actors. This controller does not clear other enemies.
- The first headless attempt crashed inside OVRPlugin/OpenXR while creating a session with no graphics device. Successful checks temporarily disabled Standalone XR initialization in the unsaved test session, then restored it. No XR assets or project settings were changed. VR rendering and Fusion multiplayer were not tested.
- Temporary verification code was removed; the spawner and reusable Editor menu remain.

## Glitch / Commander AI and arrival skills — 2026-12-08

`outputs/OtherEnemyAI/final-play.log`: `OTHER_ENEMY_SAVED_ASSETS_PASS groups=3 defaultCounts=1,0,0` and `OTHER_ENEMY_AI_VERIFY_PASS types=3 arrivalProbability=true noDuplicate=true globalBuff=true refreshExpiry=true backstab=true vent=true terminal=true`.

- Spawned Freddy, Glitch and Commander through MainScene's test controller. Confirmed root and nested objects contain no player controllers/cameras, each actor has exactly one collider, and new AI prefabs reference their respective arrival actions. MainScene saves Freddy count 1, Glitch/Commander count 0 and the existing 15-point network.
- Used deterministic success/failure samples with actual NavMesh movement to exercise the 10/40 arrival draw. Completion and disable/re-enable resume at the point without rerolling; death/respawn does not count as arrival. A vent entrance runs its skill once before entry, no skill runs inside the pipe, and point 10 departs without casting.
- Commander boosted all three types to effective level 12 without mutating their base level 10, updated speed and the skill chance to 30%, refreshed its 10-second duration without stacking, and restored each base level/speed on expiry. A level-0 enemy spawned during the buff received +2 and returned to 0 afterwards. A second cast while Freddy was inside Vent also updated its effective level and speed without interrupting traversal.
- Glitch backstab rejected front-facing, out-of-range and occluded targets; the valid rear target entered the cooldown, was captured once, played the existing AI Attack state, and Glitch warped directly to its original spawn point.

`outputs/OtherEnemyAI/regression4.log`: `OTHER_ENEMY_FRESH_BUILD_PASS noPlayerComponents=true`, `ENEMY_SPAWN_TELEPORT_VERIFY_PASS`, `FREDDY_CUSTOM_ACTION_VERIFY_PASS`, and `ENEMY_PLAY_VERIFY_PASS` after 28,138 advancing frames. Tested fresh conversion of both source player prefabs with component-dependency-aware removal, then used the existing saved Freddy scene for patrol, vision, last-seen/recovery, ordinary capture/Attack, direct spawn teleport, all five vents, departure, extra action completion/cancellation, and disable/re-enable.

The legacy capture probe overlapped room 2's new vent trigger and teleported the player to the pipe; diagnostics confirmed the target then left room 2. The test now places the capture target 0.85m to the side and faces the enemy towards it, outside both actor capsules and the vent trigger. No production capture or portal rules were changed to make this regression pass.

Headless checks temporarily disabled XR initialization and restored it; no XR/project settings were saved. The AI visibility bridge compiles and retains the existing local VR/monitor rule, but actual headset rendering, the player-controlled backstab RPC/jumpscare, and multi-peer Fusion synchronization were not exercised. Temporary verification/diagnostic code and generated scratch prefabs were removed.

## Glitch immediate close-range capture — 2026-12-08

`outputs/GlitchProximity/final-play.log` recorded `GLITCH_PROXIMITY_VERIFY_PASS immediate=true noRoll=true noRearAngle=true cooldownBypass=true wallRange=true ownWindup=true originalBackstab=true ventDepartedDisabled=true corridor=true captures=5`.

- Saved GlitchEnemy's `Proximity Kill Distance` as 1m. Tested with AI level 0, arrivalAction unassigned, ordinary sight/capture ranges reduced to 0.1m, and backstab cooldown held unavailable, isolating the new fallback from regular vision and arrival draws.
- Front-facing and behind-the-enemy targets inside the radius were captured immediately. Targets outside the radius, behind an obstruction, or outside the three-dimensional range through vertical separation stayed alive. Radius 0 disabled the fallback.
- The fallback bypassed its own 10-second backstab windup while the target still met normal backstab conditions; another custom action was not interrupted. Original backstab still completed with fallback disabled. Captures used the existing Attack and direct spawn return without duplicate callbacks.
- Vent, Departed and disabled-brain cases did not capture nearby targets. An actor on the actual MainScene NavMesh in corridor room 0 successfully captured a nearby target, independent of room adjacency metadata.
- Temporary verification code was removed. XR initialization was disabled only for the headless session and restored; no XR settings or MainScene test actors were saved. Existing network monitor exclusion was retained; no multi-peer or headset rendering test was performed.

## Shared AI-level route weight multipliers — 2026-12-08

Pure C# baseline: 12 checks passed before the change. Updated `dotnet run --no-restore --project Tests/EnemyPatrol/PatrolWeightChecks.csproj`: `PASS 51 patrol weight checks, including 400000 seeded selections.`

- Verified F = 1 + AI/40, V = species ventWeight × (1 + AI/20), B = 1 + max(0, 1 - AI/10), S = 1 at levels 0, 5, 10 and Commander-boosted 12. Explicit examples check fractional division, B's lower bound, species preference applied exactly once, disabled vent entries and unchanged zero-weight adjacency. Invalid weights/directions remain excluded.
- Ran 100,000 seeded selections against the existing chooser and another 100,000 each against equal-base F/V/B/S branches at levels 0, 10 and 12; measured frequencies stayed within 1 percentage point of the specified normalized weights.
- `outputs/PatrolWeightLevels/play.log` recorded `PATROL_LEVEL_WEIGHT_VERIFY_PASS actors=15 checks=150 types=3 baseLevels=0,5,10 boostedLevel=12`. These checks instantiated actual Freddy/Glitch/Commander prefabs on MainScene's saved NavMesh and inspected the candidate IDs and weights generated by Brain.ChooseNext, including real B/F/V connections at point 6 and B/S/F at point 4. Commander instances additionally used species ventWeight=2 to check composition with the level multiplier.
- Removed the old 1 + AI*0.15 Forward multiplier so it is not compounded with the new formula. The existing speed/wait scaling, skill chance, prefab parameters and authored base weights are retained. PatrolDirection integer values remain Forward=0, Backward=1, Same=2, Vent=3 after moving the enum into the shared calculation file for pure-C# test coverage.
- Play checks used temporary objects only, with no MainScene or prefab saves. XR initialization was temporarily disabled/restored for the headless session. Temporary verification code was removed; test bin/obj folders are ignored.

## Stationary vent transfer and physical clearance — 2026-12-08

`outputs/VentStationary/play3.log` recorded `VENT_CLEARANCE_VERIFY_PASS samples=4941` and `VENT_STATIONARY_VERIFY_PASS colliderTransfers=15 aiTraversals=15 movementReset=true multiCollider=true disabledReset=true feetInside=true aiDwell=true clearance=true`.

- All VentTeleportPoint instances inherit 1 second of continuous stationary dwell and 0.02m root-position tolerance from the prefab. Real Rigidbody/capsule trigger checks exercised short stays, continuous motion, moving then stopping, exit/re-entry, one child collider exiting while the root remains, collider disable/re-enable, and a partially overlapping actor whose feet are outside the portal. All five entrance, exit and return pairs completed 15 delayed transfers.
- Freddy, Glitch and Commander each traversed all five independent corridors. AI ingress/egress both waited at least 1 second; an AI position change restarted ingress dwell. The existing point wait is concurrent with ingress dwell, and difficulty scaling does not shorten the portal requirement. Every actor resumed on the correct exit room NavMesh.
- Sampled each route every 0.05m using each prefab's 0.7m diameter / 1.8m height capsule, shrunk by 0.015m to exclude floor contact. None of 4,941 samples overlapped pipe geometry. All five corridors have approximately 2m clear width and 3m clear height at the upper/straight section. Runtime rendered bounds (width, height, depth) were Freddy (1.835,1.800,0.590), Glitch (0.900,1.800,0.900), Commander (1.026,1.800,0.900). Freddy has the smallest side margin.
- Vent3's exit root was below the lower floor; an additional AI Standing Position child now locates the actor's feet 0.02m above that floor. Root rotation stays upright through the drop so the capsule does not tilt into the rear wall. Original portal/Destination poses and pipe geometry were preserved; the only changed existing MainScene document is the corresponding prefab-instance override plus its added child.
- Renderer inspection also found FreddyEnemy's old model GUID 98ff4ac92404c134c8595819cf536361 no longer existed. The existing model at Assets/Models/Monsters/freddy-fazbear.fbx (GUID 4467b54529c618d46ba47847bc30c71b) is reattached and normalized to 1.8m, with adapter/capture Animator references updated. Root gameplay components and settings are retained. Current model import is Generic, so humanoid/crawl animation retargeting and visual pose quality are outside these checks; no model-import settings were changed.
- XR was disabled only for headless verification and restored; network-authority branches and live headset tracking were not exercised. The Meta MRUK package logged its existing context-recreation warnings during Editor shutdown after the success marker. Temporary verification code was removed.

## Glitch current-character integration — 2026-12-08

`outputs/GlitchUpgrade/play2.log` recorded `GLITCH_UPGRADE_VERIFY_PASS` after Unity compiled the runtime/Fusion-weaved assemblies and ran MainScene in Play Mode without saving test scene changes.

- GlitchEnemy uses the MXES entry from Resources/CharacterModels (2.4m height). Runtime renderer bounds were (1.42, 2.40, 1.48)m; navigation/physics remain radius 0.35m, height 1.8m. The saved prefab uses a linked model asset.
- Two standalone close-range captures exercised the shared camera-turn/face/shake coroutine, temporary MXES visual creation/cleanup, player return to its initial position, alive reset, repeat capture, and immediate enemy return to spawn. An enemy trap respawn during the second attack did not cancel player recovery.
- A real Fusion Single-mode runner registered MainScene's GameManager and spawned a minimal temporary PlayerInfo prefab without unrelated camera/voice dependencies. Two captures set/cleared the networked EnemyCaptured state, returned the player to the configured VR spawn, and deducted exactly 10 each from a maximum battery of 100 (100 -> 90 -> 80). Re-entering the capture service for the same victim did not apply a second charge. Enemy death during the second attack still allowed the player to recover.
- The updated Glitch prefab traversed all five current MainScene vent routes (points 11–15), resumed navigation in each expected exit room, and retained stationary entry/exit waits. Temporary network prefab and verification code were removed after the run.
- The first run exposed test-fixture dependencies in MultiModePlayer (unassigned PC Glitch camera and absent Voice runner), so the isolated runner test used the same PlayerInfo with a minimal fixture. No production camera/voice code was changed.
- The test exercised host authority and the shared standalone visual coroutine, not a remote VR client or physical headset. AI transform/animation synchronization remains outside this integration. XR initialization was disabled only in the unsaved headless session and restored.

## MainMenu-VR enemy roster / AI level 0–20 — 2026-12-08

- Saved a world-space uGUI/TMP enemy setup panel and VR numeric keypad in MainMenu-VR, using its existing Canvas, EventSystem and Meta interaction surface. MainScene's existing Temporary Enemy Test Spawner now has explicit character mappings, Use Menu Settings, and no EditorOnly stripping; the runtime spawn method no longer requires Application.isEditor.
- `outputs/EnemyMenu/play1.log` recorded `ENEMY_MENU_VERIFY_PASS checks=172`. The UI checks exercised open/close, count controls, input validation, numeric keypad entry of 20, disabled boundaries, reset and text/control sizes. All controls fit the existing Meta ray surface after its intentional bounds expansion.
- A scene transition test unloaded the menu and activated the saved MainScene spawner with Freddy count 2 / AI 20, Glitch count 1 / AI 0, Commander count 1 / AI 13. All four actors sampled the requested actual BaseAILevel; AI 20 produced skill chance 0.625, and sight distance/FOV were preserved.
- A real Fusion Single-mode runner and temporary minimal PlayerInfo prefab exercised the Input Authority roster RPC, State Authority roster ownership, network snapshot application and spawner refresh. A new roster produced two Glitches at AI 20; PC submissions were rejected, unchanged replication did not recreate actors, zero counts produced no actors, and Use Menu Settings=false retained the Inspector fallback of one Freddy at AI 1.
- Two visual review passes rendered the actual world-space menu in Play Mode at 1600x1000. The second pass added a modal backdrop, hid the underlying launcher/summary, increased count-column spacing, improved summary contrast and dimmed disabled button labels. Captures are in `outputs/EnemyMenu/review2-menu.png`, `review2-settings.png` and `review2-keypad.png`.
- Final UI regression `outputs/EnemyMenu/final-ui.log` recorded `ENEMY_MENU_UI_PASS checks=160`, including legacy room/name keyboard hiding, collider blocking and preserving both input values. The keyboard GameObject is not deactivated by the menu because its original OnDisable clears those fields.
- `dotnet run --no-restore --project Tests/EnemyPatrol/PatrolWeightChecks.csproj` passed 56 checks and 400,000 seeded selections, including numeric expectations at levels 20 and Commander-boosted 22.
- No packages were added. Read the installed uGUI UICanvas.md, UIBasicLayout.md, EventSystem.md, InputModules.md, script-GraphicRaycaster.md, script-InputField.md and TMPObjectUIText.md, plus the installed Fusion XML API for the existing network stack. The CLI has no Pipeline connection, so validation used Unity batch Play Mode and camera renders. XR initialization was disabled only for unsaved test sessions and restored. Physical headset interaction, remote-client transport and a standalone Player build were not exercised; AI position/animation synchronization remains unchanged. Temporary test code/prefab were removed.

## Enemy setup relocated beside MainScene Begin — 2026-12-08

- Removed the setup UI from MainMenu-VR and moved it to MainScene's existing Begin Canvas. ENEMY SETUP is on Begin's right; its dialog opens on the right side with a backdrop that blocks Begin while editing. The original Begin position and persistent callback are preserved.
- Copied the existing Meta PointableCanvas / RayInteractable setup into that Canvas and remapped all Canvas/surface/component references to MainScene. The shared BoxCollider is a Trigger, and Collider.Raycast successfully hit both button positions. Existing EventSystem/input modules were retained.
- Scene-menu edits now queue a fresh VR roster submission instead of reusing only the player-spawn snapshot. A PlayerInfo created before the scene menu also discovers its initialized selection; the menu listens for authoritative session changes.
- `outputs/EnemyMenuMove/play.log` recorded `ENEMY_MENU_MOVE_VERIFY_PASS checks=95 besideBegin=true originalBegin=true keypad20=true sceneSpawn=true networkEdit=true reset=true triggerRaySurface=true`. Checks covered saved scene placement, cross-scene reference validation, keypad level 20, local generation, a Fusion Single runner accepting a later in-scene edit (two Glitches at AI 7), reset, and Begin entering GameState.InGame.
- Reviewed the actual saved Canvas in Play Mode: `outputs/EnemyMenuMove/beside-begin.png`, `panel.png`, `keypad.png`. Temporary verification code/prefab were removed. XR initialization was disabled only in the unsaved test session and restored; physical headset interaction and a remote transport client were not exercised.

## Vent snare — 2026-12-08

- Added local and network vent_snare prefabs, a single cube visual and BoxCollider Trigger (1.8 x 2.8 x 0.12m). MainScene contains one closed network instance in each of the five vent corridors; existing route data, portal poses and NavMesh assets were preserved.
- Open/Close/Toggle/SetOpen(bool) control the visual and detection. Activation persists across kills; players are ignored. Hits call EnemyDeathRespawn's existing immediate death/respawn flow. The optional network wrapper synchronizes IsOpen and accepts switch RPCs; standalone editor testing can use its same public methods without a Runner.
- Added an active-snare capsule sweep to EnemyPatrolBrain.UpdateVent before ordinary pipe movement. It includes initial-overlap detection, uses the actor's PhysicsScene and capsule scale/direction, grows a reusable hit buffer if necessary, and chooses the nearest snare. Portal teleports are excluded. Old physics contacts are validated against the enemy's current pose to prevent duplicate respawn deaths.
- `outputs/VentSnare/play.log` recorded `VENT_SNARE_VERIFY_PASS checks=88 networkSwitch=true rpc=true kills=15 localOverlap=true playerIgnored=true`. Freddy, Glitch and Commander each traversed all five actual vent routes at AI 20 / ventSpeed 200 and were killed exactly once, restored to room 1 / Waiting with their NavMeshAgent enabled/on mesh, and left the snare active.
- Closed-snare passage succeeded. A separate active snare placed between the main-map and pipe portal endpoints did not kill an enemy during the teleport jump. Opening a rotated, nonuniformly scaled snare around an enemy already in the pipe triggered its death; a capsule EnemyTarget player probe inside the trigger remained alive. Installed traps emitted exactly 15 kill events for the 15 route tests.
- A Fusion Single runner spawned the real network prefab and exercised default closed state, Open, Toggle, the RPC_SetOpen path, Close and Despawn. A physical headset and remote network client were not exercised. XR startup was disabled only in the unsaved test session and restored. Temporary verification code was removed; no control panel UI was added.

## Vent fire — 2026-12-08

- Added local/network vent_fire prefabs, URP flame particles and five initially idle MainScene instances. Regions follow each pipe's actual interior walls/floor/ceiling; Vent3 includes a separate lower shaft volume. Definition colliders remain disabled. Comparing scene YAML blocks with the pre-fire backup showed only the five pipe child lists changed plus the new fire blocks; previous scene objects and route settings were preserved.
- Each activation lasts 3 seconds, ignores duplicate activation requests during the burst, then snapshots current occupants and invokes death/respawn. There is no continuous damage, automatic repeat, battery penalty or additional cooldown. Future control panels bind NetworkVentFire.Fire/Open/SetOpen(true); false leaves an ongoing burst running.
- `outputs/VentFire/play.log` recorded VENT_FIRE_LOCAL_PASS, VENT_FIRE_SHAFT_PASS and VENT_FIRE_VERIFY_PASS. Freddy, Glitch and Commander were killed once at the deadline and immediately restored to spawn room 1 / Waiting with agents on the NavMesh. A local player leaving at 2 seconds survived; one entering after 2.6 seconds died; a player remaining inside died and respawned. Repeated activations succeeded. Lower-shaft occupants were killed while the space below the upper floor was excluded.
- All five saved pipe instances covered their entrance and exit standing positions, excluded neighboring pipes, started idle and used nonblocking disabled definition colliders. Live particle counts, stop/clear at completion and shader compilation were checked. A D3D11 Camera.Render capture was inspected at `outputs/VentFire/preview.png` and showed flame particles throughout the pipe.
- A Fusion Single runner exercised the real network prefab, authority timer, Fire RPC and a second activation. Both PC (whose perception target is disabled) and VR players received death events and teleported to the correct role spawn, with capture flags cleared and battery unchanged. A VR player using a monitor was still affected. No physical headset or remote transport peer was tested. XR startup was disabled only in the unsaved test session and restored; temporary verification scripts/prefab were removed.

## Room 10 control panel — 2026-12-08

- Installed a static physical panel on Room 10's south interior wall, opposite the default enemy spawn: world position (-7, 1.25, 103.37), facing into the room. Control centers range from 0.69 to 1.47m. Blueprint placeholders are two door levers (6-1 / 8-1) and six rockfall buttons (rooms 1, 2, 3, 5, 6, 7); they do not call the existing door or rockfall components. Five snare levers and five fire buttons directly reference the five scene pipe machines by patrol point 11–15, with route labels.
- Levers use Meta SDK Grabbable with controller/hand grab interactables and a fixed local X pivot. State changes have a center threshold; release aligns the grip to actual machine state. Buttons reuse the existing PokeButton prefab/persistent events. Fire rejects repeat requests while active. Labels and colored indicators reflect actual target state, including external changes. The root NetworkBehaviour sends commands to State Authority and synchronizes placeholder door preview states; machine components remain the source of actual machine state.
- `outputs/ControlPanel/play.log` recorded CONTROL_PANEL_LOCAL_PASS and CONTROL_PANEL_VERIFY_PASS. Tests sent Hover/Select/Move/Unselect/Unhover through SDK Grabbable to toggle every lever in both directions without moving the panel, exercised PokeButton Select events (including held Select), all five fire/snares, 3-second busy/rearm behavior, external snare state changing lever/label, and safe placeholder presses.
- The real saved panel and all ten saved vent machines were registered as scene NetworkObjects with a Fusion Single runner. Panel switch/button RPCs controlled the correct individual pipes, unaffected pipes stayed closed, placeholder states worked, invalid indices were ignored, and a second network fire activation completed. No physical headset or remote transport client was exercised. XR startup was disabled only in the unsaved test session and restored.
- D3D11 Camera.Render captures `outputs/ControlPanel/overview.png` and `active.png` were inspected. Text sizing/row spacing was adjusted after the first capture. The panel uses a dedicated font copy; the existing shared font asset was restored after Unity's incidental serialization upgrade. Temporary verification scripts were removed.

## Panel door and rockfall wiring — 2026-12-08

- Expanded the panel to all eight existing scene doors, with 24 controls total. Door numbers are 4-1, 6-1/6-2, 7-1, 8-1/8-2, 9-1/9-2. The two Room 10 entries retain 6-1/8-1. Corrected rockfall labels and RockTrapRoom IDs to the actual placed rooms 3–8. All machine references are direct scene references; no duplicate door/rock objects were spawned and existing vent bindings were preserved.
- Door levers down command closed and hold against AutoReturn; up opens, then releases the original two-handle mode. Panel speed defaults to 2m/s. Each DoorFloorImpact now references the actual scene floor. The original broad floor cast included doorframe colliders and prevented descent; explicit floor references removed that obstruction without changing door geometry or the existing impact/death behavior.
- Rockfall buttons set a height from panel duration / secondsPerLiftedMeter, clamped by existing rope/height limits, then arm an exact 10-second window. Collision or timeout initiates the existing fall/room death/cooldown flow. Repeated presses during arming, falling, cooldown or handle occupation are rejected. The panel does not overwrite the manual pull ratio or lift limit. Door/rock network components also support standalone panel testing before Runner registration.
- `outputs/PanelWiring/play.log` recorded PANEL_WIRING_LOCAL_PASS and PANEL_WIRING_VERIFY_PASS. SDK pointer events physically moved all eight lever controls down/up, and native PokeButton Select events armed all six traps. All doors stopped with their collider bottom around y=0.001224 (the scene floor), then returned to their original top position. Registered scene-object RPC tests confirmed closed doors resisted AutoReturn and opening restored normal mode.
- Six traps each received a matching lifted height and 10-second countdown. Repeated button presses did not extend timers. A collider/enemy entering Room 3 caused a local fall and exactly one enemy death/warp to room 1; a Room 4 entry did the same under Fusion Single. Other traps remained armed before 9.5 seconds and auto-fell at 10 seconds, landed, respected cooldown and rearmed afterward. Two total AI deaths were observed, with no duplicate callbacks.
- Inspected the expanded panel in D3D11 capture `outputs/PanelWiring/panel.png`. Temporary test code was removed and XR startup restored. A physical headset and remote transport client were not exercised. Existing local Rope_Grab/rock_fall scripts were left unchanged.

## PC minimap inside vents — 2026-12-08

- MinimapController caches bounds from the five independent pipe interiors' static wall/floor colliders. Inside a pipe it keeps the Canvas/frame and original texture alive, displays a blank dark interior, and hides player arrow, monitor markers/status and scale hint. Both small mode and M-expanded mode remain blank. Returning to the main map restores the original content without rebuilding the UI. Detection uses current position, so teleport/respawn exits require no additional state reset.
- `outputs/MinimapVent/result.txt` recorded `MINIMAP_VENT_PASS checks=80 pipes=5 modes=2 lowerShaft=true framePreserved=true texturePreserved=true exitRestores=true scenePreserved=true`. In an isolated temporary Editor scene, checks covered every pipe entrance/exit standing position, both map modes, hidden marker/status/arrow/hint, unchanged Canvas/texture identity, exit restoration and visible main-map entrances. MainScene's dirty state was preserved; no play session or scene save was needed. Temporary verification code was removed. These checks verified UI state in Unity, not a live remote PC game session.

## Vent fire cooldown — 2026-12-08

- Added TrapControlPanel.ventFireCooldownSeconds (Inspector: Vent Fire Cooldown Seconds), default 10 and minimum 0. Each linked pipe reads that setting when a burst starts, then uses its own cooldown. The existing 3-second burst/damage pulse is followed by the configured recovery period. Repeated calls do not extend recovery, and changing the setting affects the next activation. Standalone prefabs default to 10 seconds without a panel.
- NetworkVentFire replicates its recovery deadline with TickTimer and rejects all Fire/Open/SetOpen calls during recovery. Direct VentFire.Fire calls on a valid network object delegate to the network wrapper. Panel buttons show COOLDOWN Ns and remain busy until expiry. No scene serialization or other machine behavior changed.
- `outputs/VentFireCooldown/play.log` recorded VENT_FIRE_COOLDOWN_LOCAL_PASS and VENT_FIRE_COOLDOWN_VERIFY_PASS. Checks exercised default 10-second recovery after the 3-second burst, blocked button/direct API calls without deadline extension, a second pipe firing independently, a 2-second panel override, changing the setting during recovery without changing the active timer, zero recovery and immediate reuse, plus source scene-object registration and RPC activation under Fusion Single. Temporary verification code was removed; physical headset/remote peer were not exercised.

## Panel power and rockfall cooldown — 2026-12-08

- TrapControlPanel uses the existing authoritative GameManager battery, with separate Inspector settings for doors/snare (each 0.15% of maximum per second) and rock/fire (each 2% per successful panel activation). Sustained ownership is acquired only by explicit panel starts; manual/direct machine calls remain free. Busy/repeated/failed one-shots are not billed. Battery exhaustion releases panel-owned doors/snares, preserves manual devices, rejects unpaid starts, and allows already-paid bursts/falls to finish.
- Rock cooldown now defaults to 10 seconds after landing, including the network prefab fallback. Linked traps use the panel's Rock Cooldown Seconds; each arming/manual release captures that cycle's setting. Pulling and panel activation both remain blocked until the individual trap's recovery expires. Fire exposes a synchronous successful-start result so billing can refund rejected starts.
- `outputs/PanelPower/play.log` and `play-retry.log` recorded PANEL_POWER_LOCAL_PASS and PANEL_POWER_VERIFY_PASS using the actual 24-control MainScene panel and a Fusion Single runner with the actual GameManager/machine scene NetworkObjects. Checks covered standalone controls; a maximum battery of 200 to verify percentage scaling; additive continuous drain; repeated ON/RPC presses; manual door/snare/rock/fire exemption; insufficient/exact funds; disabled-effect refunds; depletion and fail-open/retraction; NO POWER/FIRING UI; one-shot completion at zero; root cost overrides; default rock recovery after landing; next-cycle recovery overrides; and disabling/re-enabling the panel.
- Temporary verification code was removed and XR startup restored without saving the test scene. Physical headset and remote peer transport were not exercised. Meta XR's existing MRUKGlobalContext shutdown messages appeared only while closing the headless test scene; no C# compilation errors or gameplay exceptions were recorded.

## Vent transition sounds — 2026-12-09

- Imported the three requested ladder_climb OGGs unchanged from the supplied ladder_enter folder. The Resources audio settings asset references all three (2.236s mono, 3.252s mono, 1.987s stereo), with separate world/traveler volume and 1–15m linear 3D attenuation. No existing audio importer/mixer or scene data was changed.
- VentTeleportPoint plays only after a successful transfer. Entrance sounds use the main-map entrance position; interior exit sounds use the main-map destination. Exterior Audio Point can override positioning. PlayerInfo chooses a clip on State Authority and sends its index/position via RPC; Input Authority renders only 2D and observers render only 3D. The local patrol AI invokes the same sound entry point after successful entrance and exit warps, without adding a second network AI sound.
- `outputs/VentAudio/play.log` recorded VENT_AUDIO_PLAYERS_PASS and VENT_AUDIO_VERIFY_PASS. Tests loaded all three clips, selected all three randomly, checked matching 2D/3D clip assignments and spatial properties, overlapping audio sources, invalid-index rejection, all five route position mappings, an explicit position override, actual stationary player transfers at both ends of every route, no pre-dwell/repeated sounds, and actual Freddy AI traversals through all five pipes with two exterior 3D cues per traversal.
- The saved scene player components ran under Fusion Single. Two spawned player fixtures exercised both Input Authority (2D only) and the observer branch (3D only) through the authority RPC. This verified source creation/routing, not a remote network transport or perceived spatial audio on a headset. XR startup was disabled only in the unsaved test session and restored; temporary fixtures/scripts were removed. MainScene's SHA-256 remained unchanged.

## Vent occupancy footstep loops — 2026-12-09

- Imported five original vent_walk OGG files unchanged. VentFootstepAudio settings reference them with volume 0.8 and 1–15m linear 3D attenuation. Vent point Start automatically adds one runtime VentFootstepLoop per authored portal route; no scene/prefab wiring changes are needed. Two exterior sources share a clip/scheduled start. A nonempty occupancy session never rerolls; only the next empty-to-occupied transition selects again.
- Occupancy is reconciled every 0.1 seconds from alive network players, local targets and AI, with shared same-frame actor snapshots and physics-scene filtering. Static pipe bounds include the lower shaft and omit portal/trap colliders. Destroying/disabling a target, player death, AI death/respawn and normal exits remove occupancy without trigger-exit counters. Each peer renders its own observed player/local-AI state.
- `outputs/VentFootsteps/final-play.log` recorded VENT_FOOTSTEPS_LOCAL_PASS, VENT_FOOTSTEPS_PLAYERS_PASS and VENT_FOOTSTEPS_VERIFY_PASS. All five routes exercised one and two occupants, same clip at both 3D endpoints, no reroll when another actor joined/left, stopping only on final exit, and two independent pipes playing simultaneously. A shortest clip was held beyond its full duration with both sources still looping; changing the candidate list did not replace it mid-session, and the next entry selected from the new list. Tests covered dead/inactive/destroyed local targets, component disable/re-enable, a network player physically using both stationary portals in every pipe (including Vent3 lower shaft), Freddy AI traversing all five routes, an AI forcibly moved outside while retaining Vent action, and an AI death/warp during Vent clearing the sound.
- Tests ran under Fusion Single and verified source playback/configuration/state, not remote transport or headset listening. Temporary scripts/prefabs were removed and XR startup restored. MainScene's SHA-256 remained unchanged; no previous audio assets or behavior were reverted.

## Authoritative enemy roster and office win — 2026-12-09

- The three existing AI prefabs now contain NetworkObject, NetworkTransform and NetworkEnemy, plus NetworkMecanimAnimator when an authored controller exists. The original prefab/component references and model settings are retained; Fusion adds its required prefab label. NetworkEnemy exposes replicated action/custom ID, room/point IDs, base/effective level, movement and death count. Client brain and NavMeshAgent are disabled; presentation continues from replicated state. Pipe entry/exit and respawn use NetworkTransform.Teleport, and AI vent transition audio uses authority RPC.
- EnemyTestSpawner retains standalone Play behavior. A network session suppresses local duplicates during scene registration, creates NPCs only on the server in InGame, registers replicas in each peer's SpawnedEnemies list, and despawns on return to Lobby. The next round constructs a fresh roster. Existing menu counts/AI levels and custom EnemyActionState APIs are preserved.
- OfficeTrigger now accepts authoritative AI and parent player colliders. Its runtime layer overrides admit Enemy/Ignore Raycast while preserving Player acceptance. Only a same-runner authoritative enemy can call the existing EndGame(WinningTeam.PC). Terminal patrol point 10 uses the same office-win path before departure, with the existing GameManager state guard preventing duplicate results.
- `outputs/EnemyNetwork/single.log` first failed the physical-office check because the saved trigger excluded AI's layer. After the runtime layer fix, `single-fixed.log` recorded ENEMY_NETWORK_SINGLE_PASS (20 checks), covering standalone NPCs, no Lobby duplicates, three network-prefab spawns, initial levels, Rally, death count, physical office collision, terminal win and second-round regeneration.
- Temporary harness/build failures are retained: initial build LogType ambiguity; session1 cached an unregistered GameManager before scene loading completed; session2 additionally hit probe file sharing; session3 moved to an empty boot scene but still queried before scene registration. The final harness waits for the valid same-runner manager and scene readiness. These failures and their corrected sources are described in Enemy/NETWORKING.md.
- `session4/host.log`, `session4/client.log` and `session4/late.log` recorded ENEMY_NETWORK_HOST_PASS / ENEMY_NETWORK_CLIENT_PASS. Three separate Windows development-player processes connected through the existing Fusion session: a host, a normal client and a client joining mid-round. Both clients used 50–100ms simulated delay and 1–2% configured loss. All peers agreed on four NPC IDs/levels, walking and settled positions, replicated custom Rally state/effective level, death/respawn, pipe action/room/position, physical office victory, empty Lobby roster, and new IDs in round two followed by terminal victory. Client attempts to spawn/kill/start actions locally were rejected. No physical XR device was involved.
- Temporary runtime/editor verification code and boot scene were removed; Editor startup was restored to MainScene and XR initialization restored. MainScene and global Build Settings were not edited; no new packages or services were installed. This change does not implement the broader capture/death redesign, result UI or full mechanism reset discussed in the audit.

### Enemy movement audio — 2026-12-09

- Imported the five supplied enemy_footsteps OGG files without modifying their bytes (SHA-256 comparison passed). Freddy, Commander and Glitch AI prefabs and MultiModePlayer reference EnemyMovementAudioSettings. Existing vent transition / occupancy audio and AI perception noise ranges remain separate.
- Runtime uses one local 3D looping source per enemy. Local AI checks planar displacement and agent velocity; network replicas use the existing replicated Moving value without enabling proxy AI. The PC player path selects the replicated character. Stop, rotation only, disable, departure, capture and discontinuous teleports suppress normal movement audio. Vent AI actions and player positions inside existing pipe bounds suppress these sounds so the established vent audio remains responsible for pipes.
- Default Glitch bands are [0,3), [3,8), [8,18) metres from the local active listener to the source. A single source stops its previous clip before changing bands. Freddy / Commander have a 15m default limit. Settings asset clamps distance boundaries to ascending values.
- `outputs/EnemyMovementAudio/play4.log` recorded ENEMY_MOVEMENT_AUDIO_VERIFY_PASS (323 runtime checks): all three real AI prefabs moved on a generated NavMesh, played their mapped clip, selected the expected clips at 1 / 3 / 8 / 17.99 / 18 / 25 / 7.99 / 2.99m, never played parallel movement sources, stopped after physical deceleration, stayed silent for rotation, stopped on disable and Warp, and remained silent with the local brain disabled. A minimal Fusion Single player fixture verified Freddy → Commander → Glitch switching, stationary / captured / VR suppression, vent interior suppression, exit resumption and despawn cleanup. Production player-prefab binding was checked separately; this did not retest full PC input, multiple processes or physical headset audibility.
- Earlier harness runs were corrected: the agent was still isStopped after initial spawn; the first stop assertion did not allow deceleration; the full PC prefab brought unrelated camera/Voice dependencies and its network motor overwrote the harness's direct transform movement, so the player audio test moved to a minimal network fixture. No production movement/camera/Voice code was changed to accommodate the harness.
- Final clean-up removed the temporary verifier and network fixture, restored Editor startup to MainScene, and kept XR initialization unchanged. Unity final-compile.log exited with code 0 after removing test code; git diff --check passed.
