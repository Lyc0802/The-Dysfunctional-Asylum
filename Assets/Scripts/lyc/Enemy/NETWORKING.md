# Enemy networking

Keep the existing Photon Fusion listen-host stack. This is an integration into an existing project; no netcode packages or services are replaced.

- `ProjectSettings/ProjectVersion.txt`: `m_EditorVersion: 6000.3.24f1`.
- `Assets/Photon/Fusion/Assemblies/Fusion.Runtime.dll`: assembly version `2.1.3.0`, read using AssemblyName.GetAssemblyName. Fusion is vendored under Assets; manifest has no NGO, Unity Netcode or Unity Transport dependency.
- `NetworkManager.cs`: `GameMode = GameMode.AutoHostOrClient` selects the existing topology.
- Installed `Fusion.Runtime.xml`, `T:Fusion.NetworkMecanimAnimator`: "synchronizing the Animator controller state from the State Authority to network proxies". Its Animator field references the existing model Animator.
- Installed `Fusion.Runtime.xml`, `M:Fusion.NetworkTransform.Teleport`: "Network the Teleport event and disable interpolation". Used for respawn and pipe transfers; walking uses NetworkTransform interpolation.

Only the host spawns and simulates AI. NetworkEnemy replicates action, room, point IDs, base/effective level, movement and death count. NetworkTransform and NetworkMecanimAnimator replicate movement/animation; client brain and NavMeshAgent are disabled. There is no prediction of AI decisions.

Network sessions create the roster in InGame and despawn it on return to Lobby. Standalone MainScene tests continue using local instances. Late join receives the existing network objects/state; menu events never create client-local duplicates.

OfficeTrigger accepts authoritative AI and PC players, using the existing GameManager.EndGame(WinningTeam.PC). Reaching terminal point 10 reports the same office victory before departure, avoiding a missed physics callback at the final point.

Pipeline/Multiplayer Play Mode are not installed. Verification therefore uses a temporary development player build for host/client cross-process checks. Probes, artifacts and logs belong to outputs/EnemyNetwork, not shipping code.

The first Single probe (`single.log`) exposed the office collider's Player-only inclusion and AI layer exclusion; OfficeTrigger.Awake now admits the AI layers. `single-fixed.log` then recorded `ENEMY_NETWORK_SINGLE_PASS checks=20 offline=true lobbyEmpty=true roster3=true authoritative=true skills=true death=true physicalOfficeWin=true terminalWin=true secondRound=true`.

The first development-build attempt (`build.log`) failed on a LogType ambiguity in temporary verification code. The probe now qualifies UnityEngine.LogType; shipping scripts were unaffected. Subsequent build/cross-process evidence is recorded in the verification report.

`session1` and `session2` reached the movement/skill/respawn/vent checks but used a cached, unregistered GameManager from the test's initial scene; the second run also exposed a shared-file read/write collision in the probe. `session3` moved to a separate empty boot scene but still acquired GameManager before Fusion completed loading. The final harness waits for the registered same-runner GameManager and scene readiness, and shares test-report files safely. These were verification harness failures, not changes to the shipping state machine.

`build-ready-fixed.log` produced the development player. `session4/host.log`, `client.log` and `late.log` recorded ENEMY_NETWORK_HOST_PASS and ENEMY_NETWORK_CLIENT_PASS in three separate processes. Host and both clients agreed on four NPC IDs, configuration, motion and settled positions, Rally effective level, death/respawn, pipe transitions, office victory, despawn and a fresh second-round roster. Clients attempted local respawn/action/death entry points without gaining authority. One client joined mid-round. Both clients enabled Fusion NetworkConditions with DelayMin=.05, DelayMax=.1, LossChanceMin=.01 and LossChanceMax=.02; these are test settings, not production configuration changes.

Existing authored Animator controllers use NetworkMecanimAnimator (currently Freddy); models without a controller retain their existing presentation. No player movement prediction, capture/death redesign, result screen or full trap reset was added in this change.
