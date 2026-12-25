using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// 怪物（PC 玩家的 Commander / Glitch / Freddy）操控時鎖定滑鼠：
///  - 本機是 PC、角色為 Commander、Glitch 或 Freddy、在 MainScene 時，滑鼠鎖在畫面中央並隱藏，轉視角不會跑出視窗。
///    （Commander 的地圖技能只用鍵盤 Q / + / -，鎖滑鼠不影響）
///  - 按 Esc 暫時解除鎖定；在畫面上按滑鼠右鍵重新鎖定。
///  - 選角面板（PCCharacterUI）開著時自動解除，才能點按鈕。
///  - 換成其他角色或離開遊戲時自動解除。
/// 執行期自動建立，不需要放進場景。
/// </summary>
public class MonsterCursorLock : MonoBehaviour
{
    private const string GameSceneName = "MainScene";

    private bool _userUnlocked; // 玩家按 Esc 主動解除
    private bool _weLocked;     // 目前是不是這支腳本鎖的

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<MonsterCursorLock>() != null) return;

        var go = new GameObject("MonsterCursorLock");
        DontDestroyOnLoad(go);
        go.AddComponent<MonsterCursorLock>();
    }

    private void Update()
    {
        if (!IsLocalMonster())
        {
            Release();
            _userUnlocked = false;
            return;
        }

        if (!Application.isFocused)
        {
            Release();
            return;
        }

        // 選角面板開著：放開滑鼠讓玩家點按鈕
        if (IsCharacterPanelOpen())
        {
            Release();
            return;
        }

        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;

        if (kb != null && kb.escapeKey.wasPressedThisFrame)
            _userUnlocked = true;
        else if (_userUnlocked && mouse != null && mouse.rightButton.wasPressedThisFrame)
            _userUnlocked = false;

        if (_userUnlocked)
            Release();
        else
            Lock();
    }

    private void OnDisable()
    {
        Release();
    }

    private void Lock()
    {
        // 視窗失焦後 Unity 會自動放開，所以每幀確認
        if (Cursor.lockState != CursorLockMode.Locked) Cursor.lockState = CursorLockMode.Locked;
        if (Cursor.visible) Cursor.visible = false;
        _weLocked = true;
    }

    private void Release()
    {
        if (!_weLocked) return;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        _weLocked = false;
    }

    private static bool IsLocalMonster()
    {
        if (!SceneManager.GetSceneByName(GameSceneName).isLoaded) return false;

        NetworkManager nm = NetworkManager.Instance;
        if (nm == null || nm.LocalDeviceType != DeviceType.PC) return false;

        NetworkRunner runner = nm.Runner;
        if (runner == null || !runner.IsRunning) return false;

        if (!runner.TryGetPlayerObject(runner.LocalPlayer, out NetworkObject obj) || obj == null) return false;
        if (!obj.TryGetComponent(out PlayerInfo info)) return false;
        if (info.Object == null || !info.Object.IsValid || !info.HasInputAuthority) return false;

        // Unknown uses Freddy movement until a character is selected (PlayerInfo.UpdatePC).
        return info.character == PCPlayerCharacter.Unknown ||
               info.character == PCPlayerCharacter.Commander ||
               info.character == PCPlayerCharacter.Glitch ||
               info.character == PCPlayerCharacter.Freddy;
    }

    private static PCCharacterUI _panel;

    private static bool IsCharacterPanelOpen()
    {
        // 只找一次（包含關閉中的），之後只看它有沒有開著；不要每幀搜尋整個場景
        if (_panel == null) _panel = FindFirstObjectByType<PCCharacterUI>(FindObjectsInactive.Include);
        return _panel != null && _panel.gameObject.activeInHierarchy;
    }
}
