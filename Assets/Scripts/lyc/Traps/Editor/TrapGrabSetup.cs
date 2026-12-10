using System;
using Fusion;
using Oculus.Interaction;
using Oculus.Interaction.Grab;
using Oculus.Interaction.HandGrab;
using UnityEditor;
using UnityEngine;

public static class TrapGrabSetup
{
    public const string BearPath = "Assets/Prefabs/Network/Traps/Bear_trap - Network.prefab";
    public const string RockPath = "Assets/Prefabs/Network/Traps/Rock_trap - Network.prefab";

    [MenuItem("Tools/Asylum/Repair Bear Trap Remote Grab")]
    public static void RepairBearRemoteGrab()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode before repairing prefabs.");
        Edit(BearPath, ConfigureBear);
        AssetDatabase.SaveAssets();
        Debug.Log("BEAR_REMOTE_GRAB_SETUP_PASS");
    }

    [MenuItem("Tools/Asylum/Repair Trap Grabs")]
    public static void Repair()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode before repairing prefabs.");
        Edit(BearPath, ConfigureBear);
        Edit(RockPath, ConfigureRock);
        AssetDatabase.SaveAssets();
        Debug.Log("TRAP_GRAB_SETUP_PASS");
    }

    private static void Edit(string path, Action<GameObject> configure)
    {
        var root = PrefabUtility.LoadPrefabContents(path);
        try { configure(root); PrefabUtility.SaveAsPrefabAsset(root, path); }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    private static T Ensure<T>(GameObject root) where T : Component
    {
        var component = root.GetComponent<T>();
        return component != null ? component : root.AddComponent<T>();
    }
    private static Transform Child(Transform parent, string name)
    {
        var child = parent.Find(name);
        if (child != null) return child;
        child = new GameObject(name).transform;
        child.SetParent(parent, false);
        return child;
    }

    private static void ConfigureBear(GameObject root)
    {
        var previousSync = root.GetComponent<NetworkTransform>();
        if (previousSync != null) UnityEngine.Object.DestroyImmediate(previousSync);
        var body = Ensure<Rigidbody>(root);
        body.isKinematic = false;
        body.useGravity = true;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        // The decorative base/jaws and GrabArea are triggers; this thin solid base lands on floors.
        var physical = Ensure<BoxCollider>(Child(root.transform, "PhysicsBody").gameObject);
        physical.isTrigger = false;
        physical.center = new Vector3(0, .023f, 0);
        physical.size = new Vector3(.5f, .04f, .5f);
        var area = Ensure<BoxCollider>(Child(root.transform, "GrabArea").gameObject);
        area.isTrigger = true;
        area.center = new Vector3(0, .08f, 0);
        area.size = new Vector3(.65f, .2f, .65f);
        var grabbable = Ensure<Grabbable>(root);
        grabbable.InjectOptionalRigidbody(body);
        grabbable.InjectOptionalTargetTransform(root.transform);
        grabbable.InjectOptionalThrowWhenUnselected(true);
        grabbable.ForceKinematicDisabled = false; // Remote proxies must remain kinematic.
        var free = Ensure<GrabFreeTransformer>(root);
        var sync = Ensure<GrabSync>(root);
        var mover = Ensure<NetworkBearTrapGrab>(root);
        mover.grabbable = grabbable; mover.grabSync = sync; mover.freeTransformer = free; mover.body = body;
        grabbable.InjectOptionalOneGrabTransformer(mover);
        grabbable.InjectOptionalTwoGrabTransformer(mover);
        SetInt(grabbable, "_maxGrabPoints", 1);
        var interaction = Child(root.transform, "ISDK_GrabInteraction").gameObject;
        var controller = Ensure<GrabInteractable>(interaction);
        controller.InjectRigidbody(body);
        controller.InjectOptionalPointableElement(grabbable);
        controller.UseClosestPointAsGrabSource = true;
        var hand = Ensure<HandGrabInteractable>(interaction);
        hand.InjectRigidbody(body);
        hand.InjectOptionalPointableElement(grabbable);
        hand.InjectSupportedGrabTypes(GrabTypeFlags.All);
        // Match the working rope's pinch/palm rules from the installed Interaction SDK prefab.
        var rope = AssetDatabase.LoadAssetAtPath<GameObject>(RockPath).GetComponentInChildren<HandGrabInteractable>(true);
        if (rope != null)
        {
            var source = new SerializedObject(rope);
            var destination = new SerializedObject(hand);
            destination.CopyFromSerializedProperty(source.FindProperty("_pinchGrabRules"));
            destination.CopyFromSerializedProperty(source.FindProperty("_palmGrabRules"));
            destination.ApplyModifiedPropertiesWithoutUndo();
        }
        var distanceInteraction = Child(root.transform, "ISDK_DistanceGrabInteraction").gameObject;
        var movement = Ensure<MoveTowardsTargetProvider>(distanceInteraction);
        var distanceController = Ensure<DistanceGrabInteractable>(distanceInteraction);
        distanceController.InjectRigidbody(body);
        distanceController.InjectOptionalPointableElement(grabbable);
        distanceController.InjectOptionalGrabSource(root.transform);
        distanceController.InjectOptionalMovementProvider(movement);
        var distanceHand = Ensure<DistanceHandGrabInteractable>(distanceInteraction);
        distanceHand.InjectAllDistanceHandGrabInteractable(hand.SupportedGrabTypes, body, hand.PinchGrabRules, hand.PalmGrabRules);
        distanceHand.InjectOptionalPointableElement(grabbable);
        distanceHand.InjectOptionalMovementProvider(movement);
        var serialized = new SerializedObject(sync);
        serialized.FindProperty("grabbable").objectReferenceValue = grabbable;
        var controllers = serialized.FindProperty("controllerGrabs");
        controllers.arraySize = 1; controllers.GetArrayElementAtIndex(0).objectReferenceValue = controller;
        var hands = serialized.FindProperty("handGrabs");
        hands.arraySize = 1; hands.GetArrayElementAtIndex(0).objectReferenceValue = hand;
        var distanceControllers = serialized.FindProperty("distanceControllerGrabs");
        distanceControllers.arraySize = 1; distanceControllers.GetArrayElementAtIndex(0).objectReferenceValue = distanceController;
        var distanceHands = serialized.FindProperty("distanceHandGrabs");
        distanceHands.arraySize = 1; distanceHands.GetArrayElementAtIndex(0).objectReferenceValue = distanceHand;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void ConfigureRock(GameObject root)
    {
        var pull = root.GetComponentInChildren<NetworkRockGrab>(true);
        if (pull == null || pull.This_rope == null) throw new InvalidOperationException("Missing rock rope handle.");
        var handle = pull.This_rope.transform;
        var area = Ensure<CapsuleCollider>(Child(handle, "GrabArea").gameObject);
        area.isTrigger = true;
        area.direction = 1;
        area.radius = 1.5f; // Handle X/Z scale .1 => 15cm radius, instead of the old 5cm.
        area.height = 2;
        area.center = Vector3.zero;
    }

    private static void SetInt(UnityEngine.Object target, string field, int value)
    {
        var serialized = new SerializedObject(target);
        serialized.FindProperty(field).intValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
