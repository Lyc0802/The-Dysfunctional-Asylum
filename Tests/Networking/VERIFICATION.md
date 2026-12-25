# Room startup camera verification

## PC room startup — 2026-12-10

The user reported “Display 1 / No cameras rendering” after creating or joining. The live Editor was paused during MainScene loading. Its log already contained successful Photon runner starts, followed by InvalidOperationException from IngameTimer.Update reading GameManager.InGameTime before Spawned. The menu camera had unloaded and the player camera had not yet been spawned.

IngameTimer now waits for a valid GameManager NetworkObject and assigned TMP text before reading its networked properties, matching the existing PreparationTimeRemaining readiness check. No Photon, firewall, region or player-spawning settings were changed.

Verified in the user's existing Unity 6000.3.24f1 Editor, starting from MainMenu-PC through its actual room input and Join button in a unique test room. The log recorded a successful PC runner, voice connection start and Player [Player:1] spawned. The game view rendered MainScene normally and responded to mouse look; the new-session log contained zero exceptions. The test session was stopped and the Editor returned to MainMenu-PC. No cross-machine join or physical VR headset test was performed.

Ignored local evidence: outputs/RoomConnection/Editor-before.log and verified-session.log. No temporary verification scripts were added. Code diff checks passed and the live Editor recompiled the change without C# errors.

## Other inspected settings

The menus retain gameBuildIndex=3 while the enabled scene list currently contains only indices 0 and 1. The observed room-start path loads lobbyBuildIndex=1 and there are no serialized LoadGameScene/LoadLobbyScene event bindings in scene/prefab assets; this unused index was left unchanged for this camera-startup fix.

## PC Build cursor — 2026-12-10

The standalone Player.log showed a successful PC spawn followed by `PointableCanvasModule: Disabling InputSystemUIInputModule.` InputModuleDeviceChecker now selects the local device in Awake, before the Meta module's exclusive Start, and maintains the matching module as the session initializes. It uses the entry menu's device setting instead of depending on whichever NetworkRunner happens to be found first.

Unknown characters already use Freddy movement, but MonsterCursorLock excluded Unknown. It now locks for this default state as well, with network readiness/input ownership checks. Cursor-unlocked mouse movement is omitted from RunnerPeerSettings.Look so UI clicks do not rotate the camera. Existing Esc release, right-click relock and character-panel release remain available.

Built MainMenu-PC at index 0 and MainScene at index 1 without changing the user's scene list. In two separate Windows Player processes connected to a unique Photon test room, the local Unknown player reported Locked/hidden cursor, InputSystemUIInputModule enabled and Meta UI module disabled. Native mouse dragging changed camera yaw. Native clicks opened and closed Enemy Setup without moving the unlocked camera. Native right-click restored locking. The desktop automation's keyboard events did not reach Unity, so Esc was verified by queuing a KeyboardState through Unity Input System in a temporary development-build probe; this was not a physical keyboard test.

## PC Build Begin — 2026-12-10

GameManager.StartGame now routes a client request to state authority. The authority validates a registered player identity and retains the Lobby-only, single-start guard. The host's direct call still uses the same round-start logic.

After unlocking the test client's cursor, a native mouse click on the actual world-space Begin button changed both host and client to Preparation, displayed the 60-second countdown and hid the lobby buttons. Probe snapshots recorded host=true/client=false and matching remaining preparation times. No new C# runtime exceptions occurred in the successful session. This used two processes on one computer, not two physical computers or a VR headset.

Ignored local evidence is in outputs/PCBuildInputFix: Player-before.log, host-locked.json, host-look.json, host-ui-click.json, client-before-begin.json, host-after-begin.json, client-after-begin.json, host2.log and client2.log. Temporary runtime probes and build helpers are removed from the project after verification.

A final PC-only development build without the runtime probe succeeded with zero build errors at outputs/PCBuildInputFix/BuildClean/AsylumInputCheck.exe. The managed assembly was checked to contain no PCBuildInputProbe type, and the user's EditorBuildSettings.asset matched its pre-task backup byte for byte. Reusing the first test output directory encountered Meta SDK's existing RuntimeActionBindings.json copy error; the final build used a fresh output directory and did not encounter it.
