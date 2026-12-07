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
