using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using Oculus.Interaction;
using Oculus.Interaction.Grab;
using Oculus.Interaction.HandGrab;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Asylum.Enemies.Editor
{
    public static class TrapControlPanelBuilder
    {
        const string Folder = "Assets/Prefabs/Traps/ControlPanel";
        public const string PrefabPath = Folder + "/Room10ControlPanel.prefab";
        static Material body, plate, metal, idle, on, busy, unwired;
        static TMP_FontAsset font;
        static readonly Color Ink = new Color32(231, 240, 242, 255);
        static readonly Color Muted = new Color32(148, 165, 173, 255);
        static Material Material(string name, Color color)
        {
            string path = Folder + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); m.color = color;
            AssetDatabase.CreateAsset(m, path); return m;
        }
        static GameObject Shape(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, PrimitiveType type = PrimitiveType.Cube)
        {
            var go = GameObject.CreatePrimitive(type); go.name = name; go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>()); return go;
        }
        static TMP_Text Text(Transform parent, string name, string value, Vector3 pos, float size, Color color, Vector2 bounds)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = pos;
            var text = go.AddComponent<TextMeshPro>(); text.font = font; text.text = value;
            text.fontSize = size; text.color = color; text.alignment = TextAlignmentOptions.Center;
            text.rectTransform.sizeDelta = bounds; text.textWrappingMode = TextWrappingModes.NoWrap;
            return text;
        }
        static void Button(TrapPanelControl control)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/PokeButton.prefab"), control.transform);
            go.name = "Push Button"; go.transform.localPosition = new Vector3(0, -.015f, -.065f);
            go.transform.localRotation = Quaternion.Euler(-90, 0, 0); go.transform.localScale = Vector3.one * .85f;
            UnityEventTools.AddPersistentListener(go.GetComponent<PokeButton>().OnClick, control.Activate);
            PrefabUtility.RecordPrefabInstancePropertyModifications(go.GetComponent<PokeButton>());
        }
        static void Lever(TrapPanelControl control)
        {
            var go = new GameObject("Grab Lever"); go.SetActive(false); go.transform.SetParent(control.transform, false);
            go.transform.localPosition = new Vector3(0, -.025f, -.075f);
            Shape(go.transform, "Shaft", new Vector3(0, 0, -.065f), new Vector3(.018f, .018f, .13f), metal);
            Shape(go.transform, "Grip", new Vector3(0, 0, -.14f), new Vector3(.10f, .042f, .042f), on, PrimitiveType.Cube);
            var hit = go.AddComponent<BoxCollider>(); hit.center = new Vector3(0, 0, -.14f); hit.size = new Vector3(.12f, .065f, .065f);
            var rb = go.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;
            var lever = go.AddComponent<TrapPanelLever>(); lever.control = control; lever.pivot = go.transform;
            var grab = go.AddComponent<Grabbable>(); grab.InjectOptionalOneGrabTransformer(lever); grab.InjectOptionalTwoGrabTransformer(lever);
            grab.InjectOptionalTargetTransform(go.transform); grab.InjectOptionalRigidbody(rb); grab.InjectOptionalThrowWhenUnselected(false);
            var serialized = new SerializedObject(grab); serialized.FindProperty("_maxGrabPoints").intValue = 1; serialized.ApplyModifiedPropertiesWithoutUndo();
            var controller = new GameObject("Controller Grab"); controller.transform.SetParent(go.transform, false);
            var ci = controller.AddComponent<GrabInteractable>(); ci.InjectAllGrabInteractable(rb); ci.InjectOptionalPointableElement(grab);
            var hand = new GameObject("Hand Grab"); hand.transform.SetParent(go.transform, false);
            var hi = hand.AddComponent<HandGrabInteractable>(); hi.InjectRigidbody(rb); hi.InjectSupportedGrabTypes(GrabTypeFlags.All); hi.InjectOptionalPointableElement(grab);
            go.transform.localRotation = Quaternion.Euler(control.kind == TrapPanelKind.Door ? lever.travelAngle : -lever.travelAngle, 0, 0); go.SetActive(true);
        }
        static TrapPanelControl Cell(TrapControlPanel panel, List<TrapPanelControl> controls, TrapPanelKind kind, string number, string route, float x, float y)
        {
            var go = new GameObject(kind + " " + number); go.transform.SetParent(panel.transform, false); go.transform.localPosition = new Vector3(x, y, 0);
            var c = go.AddComponent<TrapPanelControl>(); c.panel = panel; c.index = controls.Count; c.kind = kind; c.number = number;
            c.idleMaterial = idle; c.activeMaterial = on; c.busyMaterial = busy; c.unwiredMaterial = unwired;
            Shape(go.transform, "Mount", new Vector3(0, -.015f, -.047f), new Vector3(.32f, .22f, .025f), plate);
            Text(go.transform, "Number", number, new Vector3(0, .155f, -.07f), 1.1f, Ink, new Vector2(.4f, .065f));
            if (!string.IsNullOrEmpty(route)) Text(go.transform, "Route", route, new Vector3(0, .105f, -.07f), .55f, Muted, new Vector2(.4f, .05f));
            c.status = Text(go.transform, "Status", kind == TrapPanelKind.Door || kind == TrapPanelKind.Rockfall ? "NOT WIRED" : kind == TrapPanelKind.VentSnare ? "OFF" : "READY", new Vector3(0, -.17f, -.07f), .55f, Muted, new Vector2(.42f, .045f));
            c.indicator = Shape(go.transform, "Indicator", new Vector3(.115f, .07f, -.068f), new Vector3(.022f, .022f, .015f), c.IsWired ? idle : unwired, PrimitiveType.Sphere).GetComponent<Renderer>();
            controls.Add(c); if (c.IsLever) Lever(c); else Button(c);
            return c;
        }
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Prefabs/Traps", "ControlPanel");
            body = Material("Body", new Color32(20, 29, 34, 255)); plate = Material("Mount", new Color32(45, 60, 67, 255));
            metal = Material("Metal", new Color32(156, 172, 178, 255)); idle = Material("Idle", new Color32(52, 80, 82, 255));
            on = Material("Active", new Color32(79, 225, 164, 255)); busy = Material("Firing", new Color32(255, 107, 54, 255));
            unwired = Material("Unwired", new Color32(205, 157, 71, 255));
            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Folder + "/PanelFont.asset") == null) AssetDatabase.CopyAsset(AssetDatabase.GUIDToAssetPath("8f586378b4e144a9851e7b34d9b748ee"), Folder + "/PanelFont.asset");
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Folder + "/PanelFont.asset");
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null) return;
            var root = new GameObject("Room 10 Master Control Panel");
            try
            {
                root.AddComponent<NetworkObject>(); var panel = root.AddComponent<TrapControlPanel>(); var controls = new List<TrapPanelControl>();
                Shape(root.transform, "Backboard", Vector3.zero, new Vector3(4.4f, 1.55f, .07f), body);
                var blocker = root.AddComponent<BoxCollider>(); blocker.size = new Vector3(4.4f, 1.55f, .07f);
                Text(root.transform, "Title", "ROOM 10  /  MASTER CONTROL", new Vector3(0, .68f, -.07f), 1.8f, Ink, new Vector2(4, .14f));
                string[] titles = { "DOORS", "ROCKFALL", "VENT SNARE", "VENT FIRE" };
                float[] centers = { -1.77f, -.72f, .43f, 1.58f };
                for (int i = 0; i < 4; i++)
                {
                    Text(root.transform, titles[i], titles[i], new Vector3(centers[i], .48f, -.07f), 1.1f, Ink, new Vector2(i == 0 ? .65f : 1.05f, .12f));
                    if (i > 0) Shape(root.transform, "Divider", new Vector3(centers[i] - .56f, -.06f, -.045f), new Vector3(.008f, 1.25f, .005f), plate);
                }
                Cell(panel, controls, TrapPanelKind.Door, "6-1", "6 > 10", centers[0], .22f);
                Cell(panel, controls, TrapPanelKind.Door, "8-1", "8 > 10", centers[0], -.27f);
                int[] rocks = { 1, 2, 3, 5, 6, 7 };
                for (int i = 0; i < rocks.Length; i++) Cell(panel, controls, TrapPanelKind.Rockfall, rocks[i] + "-1", "", centers[1] + (i % 2 == 0 ? -.25f : .25f), .22f - (i / 2) * .39f);
                string[] routes = { "1 > 5", "2 > 7", "7 > 10", "9 > 10", "6 > 10" };
                for (int i = 0; i < 5; i++)
                {
                    float y = .22f - (i / 2) * .39f, dx = i % 2 == 0 ? -.25f : .25f;
                    Cell(panel, controls, TrapPanelKind.VentSnare, (i + 11).ToString(), routes[i], centers[2] + dx, y);
                    Cell(panel, controls, TrapPanelKind.VentFire, (i + 11).ToString(), routes[i], centers[3] + dx, y);
                }
                panel.controls = controls.ToArray();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
            AssetDatabase.SaveAssets();
        }
        [MenuItem("Tools/Asylum/Install Room 10 Control Panel")]
        public static void Install()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build(); var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity");
            if (UnityEngine.Object.FindFirstObjectByType<TrapControlPanel>() != null) return;
            var room = UnityEngine.Object.FindObjectsByType<EnemyRoomVolume>(FindObjectsSortMode.None).Single(r => r.roomId == 10);
            var point = UnityEngine.Object.FindObjectsByType<EnemyPatrolPoint>(FindObjectsSortMode.None).Single(p => p.id == 1);
            Vector3 center = room.bounds.bounds.center;
            // The back wall (negative Z) is opposite the main-map enemy spawn.
            Vector3 direction = point.transform.position.z >= center.z ? Vector3.back : Vector3.forward;
            Vector3 start = new Vector3(center.x - 7, 2.8f, center.z);
            Physics.SyncTransforms();
            var hits = Physics.RaycastAll(start, direction, 35, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance).ToArray();
            var wall = hits.FirstOrDefault(h => h.collider.bounds.size.y > 2 && Mathf.Abs(h.normal.y) < .2f);
            if (wall.collider == null) throw new InvalidOperationException("Room 10 back wall not found");
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
            root.name = "Room 10 Master Control Panel";
            root.transform.position = new Vector3(wall.point.x, 1.25f, wall.point.z) - direction * .07f;
            root.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
            var panel = root.GetComponent<TrapControlPanel>();
            foreach (var c in panel.controls.Where(c => c.kind == TrapPanelKind.VentSnare || c.kind == TrapPanelKind.VentFire))
            {
                var p = UnityEngine.Object.FindObjectsByType<EnemyPatrolPoint>(FindObjectsSortMode.None).Single(p => p.id == int.Parse(c.number));
                var pipe = p.exitPortal.transform.parent;
                c.snare = c.kind == TrapPanelKind.VentSnare ? pipe.GetComponentInChildren<NetworkVentSnare>(true) : null;
                c.fire = c.kind == TrapPanelKind.VentFire ? pipe.GetComponentInChildren<NetworkVentFire>(true) : null;
                if (!c.IsWired) throw new InvalidOperationException("Missing vent machine " + c.number);
                c.indicator.sharedMaterial = idle;
                PrefabUtility.RecordPrefabInstancePropertyModifications(c);
                PrefabUtility.RecordPrefabInstancePropertyModifications(c.indicator);
            }
            EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Debug.Log("CONTROL_PANEL_INSTALLED controls=" + panel.controls.Length + " wall=" + wall.collider.name + " position=" + root.transform.position);
        }

        [MenuItem("Tools/Asylum/Connect Panel Doors and Rockfalls")]
        public static void ConnectDoorsAndRockfalls()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build(); var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity");
            var rooms = UnityEngine.Object.FindObjectsByType<EnemyRoomVolume>(FindObjectsSortMode.None);
            Vector3 center = rooms.Single(r => r.roomId == 10).bounds.bounds.center;
            float HorizontalDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).sqrMagnitude;
            var links = new Dictionary<string, NetworkDoorSlide>();
            var doors = UnityEngine.Object.FindObjectsByType<NetworkDoorSlide>(FindObjectsSortMode.None);
            foreach (var group in doors.GroupBy(d => rooms.Where(r => r.roomId != 10)
                         .OrderBy(r => HorizontalDistance(d.transform.position, r.bounds.bounds.center)).First().roomId).OrderBy(g => g.Key))
            {
                int sequence = 0;
                foreach (var door in group.OrderBy(d => HorizontalDistance(d.transform.position, center)))
                    links.Add(group.Key + "-" + ++sequence, door);
            }
            if (links.Count != 8) throw new InvalidOperationException("Expected eight scene doors; inspect before changing panel layout.");
            var contents = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var template = contents.GetComponent<TrapControlPanel>();
                if (template.controls.Count(c => c.kind == TrapPanelKind.Door) != 8)
                {
                    foreach (var c in template.controls.Where(c => c.kind == TrapPanelKind.Door).ToArray()) UnityEngine.Object.DestroyImmediate(c.gameObject);
                    var existing = template.controls.Where(c => c != null).ToArray();
                    foreach (var c in existing) c.transform.localPosition += Vector3.right * .17f;
                    contents.transform.Find("Backboard").localScale = new Vector3(5.5f, 1.55f, .07f);
                    contents.GetComponent<BoxCollider>().size = new Vector3(5.5f, 1.55f, .07f);
                    float[] centers = { -1.91f, -.55f, .6f, 1.75f };
                    string[] names = { "DOORS", "ROCKFALL", "VENT SNARE", "VENT FIRE" };
                    for (int i = 0; i < names.Length; i++)
                    {
                        var title = contents.transform.Find(names[i]); title.localPosition = new Vector3(centers[i], .48f, -.07f);
                        if (i == 0) title.GetComponent<TMP_Text>().rectTransform.sizeDelta = new Vector2(1.4f, .12f);
                    }
                    var dividers = contents.transform.Cast<Transform>().Where(t => t.name == "Divider").OrderBy(t => t.localPosition.x).ToArray();
                    for (int i = 0; i < dividers.Length; i++) dividers[i].localPosition = new Vector3(new[] { -1.15f, .025f, 1.175f }[i], -.06f, -.045f);
                    var list = new List<TrapPanelControl>(); int cell = 0;
                    foreach (var pair in links)
                    {
                        Cell(template, list, TrapPanelKind.Door, pair.Key, "ROOM " + pair.Key.Split('-')[0],
                            centers[0] + (cell % 3 - 1) * .42f, .22f - cell / 3 * .39f);
                        cell++;
                    }
                    list.AddRange(existing); template.controls = list.ToArray();
                }
                // The placed traps differ from the old sketch: actual rooms are 3–8.
                var rocks = template.controls.Where(c => c.kind == TrapPanelKind.Rockfall).OrderBy(c => c.index).ToArray();
                for (int i = 0; i < rocks.Length; i++)
                {
                    rocks[i].number = (i + 3) + "-1"; rocks[i].name = "Rockfall " + rocks[i].number;
                    rocks[i].transform.Find("Number").GetComponent<TMP_Text>().text = rocks[i].number;
                }
                for (int i = 0; i < template.controls.Length; i++) template.controls[i].index = i;
                template.rockTriggerSeconds = 10;
                PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
            var panel = UnityEngine.Object.FindFirstObjectByType<TrapControlPanel>();
            foreach (var c in panel.controls)
            {
                if (c.kind == TrapPanelKind.Door)
                {
                    c.door = links[c.number];
                    var impact = c.door.GetComponent<DoorFloorImpact>();
                    Vector3 origin = c.door.transform.position; origin.y = 1;
                    var ground = Physics.RaycastAll(origin, Vector3.down, 5, ~0, QueryTriggerInteraction.Ignore)
                        .Where(h => h.normal.y > .5f && h.collider.GetComponentInParent<NetworkObject>() == null)
                        .OrderBy(h => h.distance).FirstOrDefault();
                    if (ground.collider == null) throw new InvalidOperationException("Missing floor for door " + c.number);
                    impact.floorCollider = ground.collider;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(impact);
                }
                else if (c.kind == TrapPanelKind.Rockfall)
                {
                    int roomId = int.Parse(c.number.Split('-')[0]);
                    c.rock = UnityEngine.Object.FindObjectsByType<NetworkRockFall>(FindObjectsSortMode.None)
                        .Single(r => EnemyRoomVolume.FindRoom(r.transform.position) == roomId);
                    var room = c.rock.GetComponentInParent<RockTrapRoom>(); room.roomId = roomId;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(room);
                }
                else continue;
                c.status.text = c.kind == TrapPanelKind.Door ? "OPEN" : "READY";
                c.indicator.sharedMaterial = idle;
                PrefabUtility.RecordPrefabInstancePropertyModifications(c);
                PrefabUtility.RecordPrefabInstancePropertyModifications(c.status);
                PrefabUtility.RecordPrefabInstancePropertyModifications(c.indicator);
                Debug.Log("PANEL_WIRED " + c.kind + " " + c.number + " -> " + c.Target.name + " " + c.Target.transform.position);
            }
            EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
        }
    }
}
