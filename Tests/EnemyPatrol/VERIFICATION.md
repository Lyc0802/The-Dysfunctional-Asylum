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
