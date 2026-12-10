# Room startup camera verification

## PC room startup — 2026-12-10

The user reported “Display 1 / No cameras rendering” after creating or joining. The live Editor was paused during MainScene loading. Its log already contained successful Photon runner starts, followed by InvalidOperationException from IngameTimer.Update reading GameManager.InGameTime before Spawned. The menu camera had unloaded and the player camera had not yet been spawned.

IngameTimer now waits for a valid GameManager NetworkObject and assigned TMP text before reading its networked properties, matching the existing PreparationTimeRemaining readiness check. No Photon, firewall, region or player-spawning settings were changed.

Verified in the user's existing Unity 6000.3.24f1 Editor, starting from MainMenu-PC through its actual room input and Join button in a unique test room. The log recorded a successful PC runner, voice connection start and Player [Player:1] spawned. The game view rendered MainScene normally and responded to mouse look; the new-session log contained zero exceptions. The test session was stopped and the Editor returned to MainMenu-PC. No cross-machine join or physical VR headset test was performed.

Ignored local evidence: outputs/RoomConnection/Editor-before.log and verified-session.log. No temporary verification scripts were added. Code diff checks passed and the live Editor recompiled the change without C# errors.

## Other inspected settings

The menus retain gameBuildIndex=3 while the enabled scene list currently contains only indices 0 and 1. The observed room-start path loads lobbyBuildIndex=1 and there are no serialized LoadGameScene/LoadLobbyScene event bindings in scene/prefab assets; this unused index was left unchanged for this camera-startup fix.
