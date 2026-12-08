using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Asylum.Enemies.Editor
{
    public static class EnemyMenuSetup
    {
        private static readonly Color Panel = new Color32(22, 32, 47, 255);
        private static readonly Color Row = new Color32(32, 45, 62, 255);
        private static readonly Color Button = new Color32(49, 71, 92, 255);
        private static readonly Color Accent = new Color32(95, 205, 222, 255);
        private static readonly Color Text = new Color32(242, 247, 252, 255);
        private static readonly Color Muted = new Color32(180, 199, 216, 255);
        private static TMP_FontAsset font;

        [MenuItem("Tools/Asylum/Add VR Enemy Setup Menu")]
        public static void Install()
        {
            var menuScene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu-VR.unity");
            var sourceCanvas = menuScene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Canvas>(true))
                .First(c => c.name == "Canvas" && c.transform.Find("RoomName") != null);
            var sourceMenu = sourceCanvas.GetComponentInChildren<EnemySetupMenu>(true);
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity", OpenSceneMode.Additive);
            var begin = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<UnityEngine.UI.Button>(true))
                .First(b => b.GetComponentsInChildren<TMP_Text>(true).Any(t => t.text.Trim() == "Begin"));
            var canvas = begin.GetComponentInParent<Canvas>();
            var menu = canvas.GetComponentInChildren<EnemySetupMenu>(true);
            if (menu == null)
            {
                if (sourceMenu != null) menu = UnityEngine.Object.Instantiate(sourceMenu.gameObject, canvas.transform, false).GetComponent<EnemySetupMenu>();
                else { CreateMenu(canvas); menu = canvas.GetComponentInChildren<EnemySetupMenu>(true); }
                menu.name = "EnemySetupMenu";
            }
            CopyVRInteraction(sourceCanvas, canvas);
            Polish(menu);
            ApplyBeginLayout(menu);
            var spawner = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<EnemyTestSpawner>(true)).FirstOrDefault();
            if (spawner == null) throw new InvalidOperationException("MainScene's enemy spawner is missing.");
            spawner.gameObject.tag = "Untagged";
            spawner.useMenuSettings = true;
            foreach (var group in spawner.groups)
            {
                string path = AssetDatabase.GetAssetPath(group.enemyPrefab);
                if (path == FreddyEnemyBuilder.PrefabPath) group.character = PCPlayerCharacter.Freddy;
                else if (path == OtherEnemyAIBuilder.GlitchPath) group.character = PCPlayerCharacter.Glitch;
                else if (path == OtherEnemyAIBuilder.CommanderPath) group.character = PCPlayerCharacter.Commander;
            }
            EditorSceneManager.SaveScene(scene);
            if (sourceMenu != null)
            {
                UnityEngine.Object.DestroyImmediate(sourceMenu.gameObject);
                var background = sourceCanvas.transform.Find("Image").GetComponent<RectTransform>();
                background.sizeDelta = new Vector2(200, 100); background.anchoredPosition = Vector2.zero;
                var collider = sourceCanvas.transform.Find("collider").GetComponent<BoxCollider>();
                collider.center = Vector3.zero; collider.size = new Vector3(206, 107, 1);
                EditorSceneManager.SaveScene(menuScene);
            }
            AssetDatabase.SaveAssets();
        }

        public static void PolishSavedMenu()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity");
            var menu = UnityEngine.Object.FindFirstObjectByType<EnemySetupMenu>(FindObjectsInactive.Include);
            Polish(menu); ApplyBeginLayout(menu);
            EditorSceneManager.SaveScene(scene);
        }

        private static void ApplyBeginLayout(EnemySetupMenu menu)
        {
            var ui = menu.UI;
            ui.open.GetComponent<RectTransform>().anchoredPosition = new Vector2(190, 0);
            ui.open.GetComponent<RectTransform>().sizeDelta = new Vector2(160, 30);
            var text = ui.open.GetComponentInChildren<TMP_Text>();
            text.fontSize = 14; text.rectTransform.sizeDelta = new Vector2(160, 30);
            ui.summary.enabled = false;
            ui.panel.GetComponent<RectTransform>().anchoredPosition = new Vector2(240, 0);
            ui.dimmer.GetComponent<RectTransform>().anchoredPosition = new Vector2(125, 0);
            ui.dimmer.GetComponent<RectTransform>().sizeDelta = new Vector2(460, 190);
            var box = menu.GetComponentInParent<Canvas>().transform.Find("collider").GetComponent<BoxCollider>();
            box.center = new Vector3(125, 0, 0); box.size = new Vector3(460, 190, 1); box.isTrigger = true;
        }

        private static void CopyVRInteraction(Canvas source, Canvas target)
        {
            var map = new Dictionary<UnityEngine.Object, UnityEngine.Object>
            { [source] = target, [source.gameObject] = target.gameObject, [source.transform] = target.transform };
            foreach (string name in new[] { "collider", "plane surface" })
            {
                var from = source.transform.Find(name);
                var to = target.transform.Find(name);
                if (to == null) { to = UnityEngine.Object.Instantiate(from.gameObject, target.transform, false).transform; to.name = name; }
                var oldComponents = from.GetComponents<Component>(); var newComponents = to.GetComponents<Component>();
                for (int i = 0; i < oldComponents.Length; i++) map[oldComponents[i]] = newComponents[i];
                map[from.gameObject] = to.gameObject;
            }
            var sources = source.GetComponents<MonoBehaviour>().Where(c => c != null &&
                (c.GetType().Name == "PointableCanvas" || c.GetType().Name == "RayInteractable")).ToArray();
            foreach (var from in sources)
            {
                var to = target.GetComponent(from.GetType());
                if (to == null) to = target.gameObject.AddComponent(from.GetType());
                EditorUtility.CopySerialized(from, to); map[from] = to;
            }
            foreach (var item in map.Values.OfType<Component>().Distinct())
            {
                if (item is Transform || item is Canvas) continue;
                var data = new SerializedObject(item); var property = data.GetIterator();
                while (property.Next(true))
                    if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue != null &&
                        property.name != "m_GameObject" && map.TryGetValue(property.objectReferenceValue, out var replacement))
                        property.objectReferenceValue = replacement;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void Polish(EnemySetupMenu menu)
        {
            var ui = menu.UI;
            ui.legacyKeyboards = UnityEngine.Object.FindObjectsByType<Microsoft.MixedReality.Toolkit.Experimental.UI.NonNativeKeyboard>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(k => k.gameObject.scene == menu.gameObject.scene).Select(k => k.gameObject).Distinct().ToArray();
            ui.summary.color = Text;
            if (ui.dimmer == null)
            {
                var dimmer = Box("SettingsModalBackdrop", menu.transform, new Vector2(0, -11), new Vector2(206, 182), new Color32(10, 16, 24, 250), true);
                dimmer.SetSiblingIndex(ui.panel.transform.GetSiblingIndex());
                ui.dimmer = dimmer.gameObject;
            }
            ui.dimmer.SetActive(false);
            foreach (var row in ui.rows)
            {
                row.lessCount.GetComponent<RectTransform>().anchoredPosition = new Vector2(-23, 0);
                row.moreCount.GetComponent<RectTransform>().anchoredPosition = new Vector2(19, 0);
                row.countLabel.rectTransform.anchoredPosition = new Vector2(-2, 0);
            }
            ui.panel.transform.Find("CountHeader").GetComponent<RectTransform>().anchoredPosition = new Vector2(-2, 43);
            EditorUtility.SetDirty(menu);
        }

        private static void CreateMenu(Canvas canvas)
        {
            font = canvas.GetComponentsInChildren<TMP_Text>(true).First(t => t.font != null).font;
            var root = Rect("EnemySetupMenu", canvas.transform, Vector2.zero, Vector2.zero);
            var ui = new EnemySetupUI();
            ui.open = MakeButton("OpenEnemySetup", root, new Vector2(0, -58), new Vector2(100, 24), "ENEMY SETUP", 10);
            ui.summary = Label("SelectionSummary", root, new Vector2(0, -82), new Vector2(190, 14), "1 enemy selected", 8, new Color32(53, 67, 82, 255));
            var panel = Box("EnemySettingsPanel", root, Vector2.zero, new Vector2(270, 220), Panel, true);
            panel.localScale = Vector3.one * .7f;
            var shadow = panel.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = new Color(0, 0, 0, .4f); shadow.effectDistance = new Vector2(0, -4);
            ui.panel = panel.gameObject;
            Label("Title", panel, new Vector2(0, 86), new Vector2(238, 26), "ENEMY SETUP", 18, Text, true);
            Label("Help", panel, new Vector2(0, 65), new Vector2(238, 16), "Count 0 = off   |   AI Level 0-20", 8.5f, Muted);
            Label("EnemyHeader", panel, new Vector2(-73, 43), new Vector2(78, 15), "ENEMY", 8, Muted);
            Label("CountHeader", panel, new Vector2(-6, 43), new Vector2(64, 15), "COUNT", 8, Muted);
            Label("AIHeader", panel, new Vector2(83, 43), new Vector2(80, 15), "AI LEVEL", 8, Muted);
            var characters = new[] { PCPlayerCharacter.Freddy, PCPlayerCharacter.Glitch, PCPlayerCharacter.Commander };
            ui.rows = new EnemySetupRow[characters.Length];
            for (int i = 0; i < characters.Length; i++)
            {
                float y = 19 - i * 36;
                var rowRoot = Box(characters[i] + "Row", panel, new Vector2(0, y), new Vector2(246, 32), Row, false);
                Label("Name", rowRoot, new Vector2(-72, 0), new Vector2(78, 24), characters[i].ToString(), 11, Text, true);
                ui.rows[i] = new EnemySetupRow
                {
                    character = characters[i],
                    lessCount = MakeButton("LessCount", rowRoot, new Vector2(-27, 0), new Vector2(20, 24), "-", 15),
                    moreCount = MakeButton("MoreCount", rowRoot, new Vector2(15, 0), new Vector2(20, 24), "+", 15),
                    countLabel = Label("Count", rowRoot, new Vector2(-6, 0), new Vector2(20, 24), i == 0 ? "1" : "0", 13, Text, true),
                    lessAI = MakeButton("LessAI", rowRoot, new Vector2(56, 0), new Vector2(20, 24), "-", 15),
                    moreAI = MakeButton("MoreAI", rowRoot, new Vector2(110, 0), new Vector2(20, 24), "+", 15),
                    aiLevelInput = MakeInput(rowRoot)
                };
            }
            ui.reset = MakeButton("ResetDefaults", panel, new Vector2(-85, -88), new Vector2(58, 24), "RESET", 9);
            ui.total = Label("Total", panel, new Vector2(0, -88), new Vector2(98, 24), "TOTAL  1", 10, Muted, true);
            ui.close = MakeButton("CloseSettings", panel, new Vector2(85, -88), new Vector2(58, 24), "DONE", 9, true);
            CreateNumberPad(panel, ui);
            var controller = root.gameObject.AddComponent<EnemySetupMenu>(); controller.Configure(ui);
            ui.numberPad.SetActive(false); ui.panel.SetActive(false);

            // Extend the existing backdrop / Meta ray surface to include the new controls.
            var background = canvas.transform.Find("Image") as RectTransform;
            if (background != null) { background.sizeDelta = new Vector2(200, 150); background.anchoredPosition = new Vector2(0, -25); }
            var collider = canvas.transform.Find("collider")?.GetComponent<BoxCollider>();
            if (collider != null) { collider.center = new Vector3(0, -11, 0); collider.size = new Vector3(206, 182, 1); }
        }

        private static void CreateNumberPad(RectTransform parent, EnemySetupUI ui)
        {
            var pad = Box("AILevelNumberPad", parent, Vector2.zero, new Vector2(270, 220), Panel, true);
            ui.numberPad = pad.gameObject;
            ui.numberTitle = Label("NumberTitle", pad, new Vector2(0, 87), new Vector2(240, 24), "AI LEVEL", 13, Text, true);
            Label("NumberRange", pad, new Vector2(0, 65), new Vector2(240, 14), "Enter a value from 0 to 20", 8.5f, Muted);
            Box("ValueBackground", pad, new Vector2(0, 36), new Vector2(150, 32), Row, false);
            ui.numberValue = Label("NumberValue", pad, new Vector2(0, 36), new Vector2(150, 32), "1", 21, Accent, true);
            ui.digits = new UnityEngine.UI.Button[10];
            for (int n = 1; n <= 9; n++)
            {
                int i = n - 1;
                ui.digits[n] = MakeButton("Digit" + n, pad, new Vector2((i % 3 - 1) * 53, 1 - i / 3 * 30), new Vector2(45, 26), n.ToString(), 13);
            }
            ui.numberDelete = MakeButton("DeleteDigit", pad, new Vector2(-53, -89), new Vector2(45, 26), "DEL", 9);
            ui.digits[0] = MakeButton("Digit0", pad, new Vector2(0, -89), new Vector2(45, 26), "0", 13);
            ui.numberDone = MakeButton("NumberDone", pad, new Vector2(53, -89), new Vector2(45, 26), "DONE", 9, true);
        }

        private static TMP_InputField MakeInput(Transform parent)
        {
            var root = Box("AILevelInput", parent, new Vector2(82, 0), new Vector2(28, 24), new Color32(16, 25, 38, 255), true);
            var input = root.gameObject.AddComponent<TMP_InputField>();
            var viewport = Rect("TextArea", root, Vector2.zero, new Vector2(24, 22));
            viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var text = Label("Value", viewport, Vector2.zero, new Vector2(24, 22), "1", 13, Accent, true);
            input.textViewport = viewport; input.textComponent = text;
            input.targetGraphic = root.GetComponent<UnityEngine.UI.Image>();
            input.contentType = TMP_InputField.ContentType.IntegerNumber;
            input.characterValidation = TMP_InputField.CharacterValidation.Digit;
            input.characterLimit = 2; input.lineType = TMP_InputField.LineType.SingleLine;
            input.shouldHideSoftKeyboard = true; input.text = "1";
            return input;
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = 5; rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position; rect.sizeDelta = size;
            return rect;
        }
        private static RectTransform Box(string name, Transform parent, Vector2 position, Vector2 size, Color color, bool raycast)
        {
            var rect = Rect(name, parent, position, size);
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>(); image.color = color; image.raycastTarget = raycast;
            return rect;
        }
        private static TMP_Text Label(string name, Transform parent, Vector2 position, Vector2 size, string value, float fontSize, Color color, bool bold = false)
        {
            var rect = Rect(name, parent, position, size);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font; text.fontSize = fontSize; text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            text.text = value; text.color = color; text.raycastTarget = false;
            text.alignment = TextAlignmentOptions.Center; text.textWrappingMode = TextWrappingModes.NoWrap;
            text.margin = Vector4.zero;
            return text;
        }
        private static UnityEngine.UI.Button MakeButton(string name, Transform parent, Vector2 position, Vector2 size, string text, float fontSize, bool primary = false)
        {
            var root = Box(name, parent, position, size, primary ? Accent : Button, true);
            var button = root.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = root.GetComponent<UnityEngine.UI.Image>();
            var colors = button.colors;
            colors.normalColor = Color.white; colors.highlightedColor = new Color32(185, 230, 244, 255);
            colors.pressedColor = new Color32(120, 174, 195, 255); colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = new Color(.55f, .6f, .65f, .45f); colors.fadeDuration = .12f; button.colors = colors;
            Label("Label", root, Vector2.zero, size, text, fontSize, primary ? Panel : Text, true);
            return button;
        }
    }
}
