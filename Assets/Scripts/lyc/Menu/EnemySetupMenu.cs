using System;
using System.Collections.Generic;
using Asylum.Enemies;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

[Serializable]
public class EnemySetupRow
{
    public PCPlayerCharacter character;
    public TMP_Text countLabel;
    public TMP_InputField aiLevelInput;
    public UnityEngine.UI.Button lessCount, moreCount, lessAI, moreAI;
}

[Serializable]
public class EnemySetupUI
{
    public GameObject panel, numberPad, dimmer;
    public UnityEngine.UI.Button open, close, reset, numberDone, numberDelete;
    public UnityEngine.UI.Button[] digits;
    public TMP_Text summary, total, numberTitle, numberValue;
    public EnemySetupRow[] rows;
    public GameObject[] legacyKeyboards;
}

public class EnemySetupMenu : MonoBehaviour
{
    [SerializeField] private EnemySetupUI ui;
    [Tooltip("Optional UI sound / feedback hook.")]
    public UnityEvent onInteraction = new UnityEvent();
    private PCPlayerCharacter? editing;
    private bool replaceDigit;
    private readonly List<KeyboardState> hiddenKeyboards = new List<KeyboardState>();
    private sealed class KeyboardState
    {
        public CanvasGroup group;
        public float alpha;
        public bool blocksRaycasts, interactable;
        public Collider[] colliders;
        public bool[] colliderEnabled;
        public TMP_InputField[] inputs;
        public string[] values;
    }
    public EnemySetupUI UI => ui;
    public void Configure(EnemySetupUI value) => ui = value;

    private void Awake()
    {
        if (!EnemySpawnSession.HasSelection) EnemySpawnSession.ResetDefaults();
        ui.open.onClick.AddListener(() => ShowSettings(true));
        ui.close.onClick.AddListener(() => ShowSettings(false));
        ui.reset.onClick.AddListener(ResetSettings);
        ui.numberDone.onClick.AddListener(CloseNumberPad);
        ui.numberDelete.onClick.AddListener(DeleteDigit);
        for (int i = 0; i < ui.digits.Length; i++)
        {
            int digit = i;
            ui.digits[i].onClick.AddListener(() => EnterDigit(digit));
        }
        foreach (var item in ui.rows)
        {
            var row = item;
            row.lessCount.onClick.AddListener(() => ChangeCount(row.character, -1));
            row.moreCount.onClick.AddListener(() => ChangeCount(row.character, 1));
            row.lessAI.onClick.AddListener(() => ChangeAI(row.character, -1));
            row.moreAI.onClick.AddListener(() => ChangeAI(row.character, 1));
            row.aiLevelInput.onSelect.AddListener(_ => EditAILevel(row.character));
            row.aiLevelInput.onValueChanged.AddListener(value =>
            {
                if (int.TryParse(value, out int level)) SetAILevel(row.character, level);
            });
            row.aiLevelInput.onEndEdit.AddListener(_ => Refresh());
        }
        ShowSettings(false);
    }

    public void ShowSettings(bool visible)
    {
        SetLegacyKeyboardsHidden(visible);
        editing = null;
        ui.numberPad.SetActive(false);
        if (ui.dimmer != null) ui.dimmer.SetActive(visible);
        ui.open.gameObject.SetActive(!visible);
        ui.summary.gameObject.SetActive(!visible);
        ui.panel.SetActive(visible);
        Refresh();
    }

    private void SetLegacyKeyboardsHidden(bool hidden)
    {
        if (!hidden)
        {
            foreach (var state in hiddenKeyboards)
            {
                if (state.group != null)
                {
                    state.group.alpha = state.alpha; state.group.blocksRaycasts = state.blocksRaycasts;
                    state.group.interactable = state.interactable;
                }
                for (int i = 0; i < state.colliders.Length; i++)
                    if (state.colliders[i] != null) state.colliders[i].enabled = state.colliderEnabled[i];
                for (int i = 0; i < state.inputs.Length; i++)
                    if (state.inputs[i] != null) state.inputs[i].SetTextWithoutNotify(state.values[i]);
            }
            hiddenKeyboards.Clear(); return;
        }
        if (hiddenKeyboards.Count > 0 || ui.legacyKeyboards == null) return;
        foreach (var root in ui.legacyKeyboards)
        {
            if (root == null) continue;
            var group = root.GetComponent<CanvasGroup>();
            if (group == null) group = root.AddComponent<CanvasGroup>();
            var keyboards = root.GetComponents<Microsoft.MixedReality.Toolkit.Experimental.UI.NonNativeKeyboard>();
            var state = new KeyboardState
            {
                group = group, alpha = group.alpha, blocksRaycasts = group.blocksRaycasts, interactable = group.interactable,
                colliders = root.GetComponentsInChildren<Collider>(true), inputs = new TMP_InputField[keyboards.Length], values = new string[keyboards.Length]
            };
            state.colliderEnabled = new bool[state.colliders.Length];
            for (int i = 0; i < state.colliders.Length; i++)
            { state.colliderEnabled[i] = state.colliders[i].enabled; state.colliders[i].enabled = false; }
            for (int i = 0; i < keyboards.Length; i++)
            {
                state.inputs[i] = keyboards[i].InputField;
                state.values[i] = state.inputs[i] != null ? state.inputs[i].text : "";
            }
            // Do not deactivate the keyboard: its OnDisable clears the room/name fields.
            group.alpha = 0; group.blocksRaycasts = false; group.interactable = false;
            hiddenKeyboards.Add(state);
        }
    }

    private void OnEnable() => EnemySpawnSession.Changed += Refresh;
    private void OnDisable()
    {
        EnemySpawnSession.Changed -= Refresh;
        SetLegacyKeyboardsHidden(false);
    }

    private void SubmitSelection()
    {
        foreach (var player in FindObjectsByType<PlayerInfo>(FindObjectsSortMode.None))
            if (player.Object != null && player.Object.IsValid && player.HasInputAuthority && player.Device == DeviceType.VR)
            { player.QueueEnemyRosterSelection(); break; }
    }

    public void SetCount(PCPlayerCharacter character, int count)
    {
        if (!EnemySpawnSession.TryGet(character, out var selection)) return;
        EnemySpawnSession.Set(character, count, selection.aiLevel);
        SubmitSelection();
        Refresh(); onInteraction.Invoke();
    }

    public void SetAILevel(PCPlayerCharacter character, int level)
    {
        if (!EnemySpawnSession.TryGet(character, out var selection)) return;
        EnemySpawnSession.Set(character, selection.count, level);
        SubmitSelection();
        Refresh(); onInteraction.Invoke();
    }

    private void ChangeCount(PCPlayerCharacter character, int delta)
    {
        if (EnemySpawnSession.TryGet(character, out var selection)) SetCount(character, selection.count + delta);
    }
    private void ChangeAI(PCPlayerCharacter character, int delta)
    {
        if (EnemySpawnSession.TryGet(character, out var selection)) SetAILevel(character, selection.aiLevel + delta);
    }

    public void ResetSettings()
    {
        EnemySpawnSession.ResetDefaults();
        SubmitSelection();
        CloseNumberPad(); Refresh(); onInteraction.Invoke();
    }

    public void EditAILevel(PCPlayerCharacter character)
    {
        if (!EnemySpawnSession.TryGet(character, out _)) return;
        editing = character; replaceDigit = true;
        ui.numberTitle.text = character + "  /  AI LEVEL";
        ui.numberPad.SetActive(true);
        Refresh();
    }

    public void EnterDigit(int digit)
    {
        if (!editing.HasValue || digit < 0 || digit > 9) return;
        EnemySpawnSession.TryGet(editing.Value, out var selection);
        int next = replaceDigit ? digit : selection.aiLevel * 10 + digit;
        if (next > EnemySpawnSession.MaximumAILevel) return;
        replaceDigit = false;
        SetAILevel(editing.Value, next);
    }

    public void DeleteDigit()
    {
        if (!editing.HasValue) return;
        EnemySpawnSession.TryGet(editing.Value, out var selection);
        replaceDigit = false;
        SetAILevel(editing.Value, selection.aiLevel / 10);
    }
    public void CloseNumberPad()
    {
        editing = null;
        ui.numberPad.SetActive(false);
        Refresh();
    }

    private void Refresh()
    {
        int total = 0;
        foreach (var row in ui.rows)
        {
            if (!EnemySpawnSession.TryGet(row.character, out var selection)) continue;
            total += selection.count;
            row.countLabel.text = selection.count.ToString();
            row.aiLevelInput.SetTextWithoutNotify(selection.aiLevel.ToString());
            SetInteractable(row.lessCount, selection.count > 0);
            SetInteractable(row.moreCount, selection.count < EnemySpawnSession.MaximumCount);
            SetInteractable(row.lessAI, selection.aiLevel > 0);
            SetInteractable(row.moreAI, selection.aiLevel < EnemySpawnSession.MaximumAILevel);
        }
        ui.total.text = "TOTAL  " + total;
        ui.summary.text = total + (total == 1 ? " enemy selected" : " enemies selected");
        if (editing.HasValue && EnemySpawnSession.TryGet(editing.Value, out var current))
            ui.numberValue.text = current.aiLevel.ToString();
    }

    private static void SetInteractable(UnityEngine.UI.Button button, bool enabled)
    {
        button.interactable = enabled;
        var label = button.GetComponentInChildren<TMP_Text>();
        if (label != null) label.alpha = enabled ? 1 : .3f;
    }
}
