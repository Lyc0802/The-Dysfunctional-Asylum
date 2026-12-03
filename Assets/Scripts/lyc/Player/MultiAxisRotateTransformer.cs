using System;
using Oculus.Interaction;
using UnityEngine;

/// <summary>
/// Uses GrabFreeTransformer's rotation and rotation constraints only.
/// Hand translation and scaling are discarded. Each parent-local Euler axis
/// independently chooses whether its rotation also orbits an anchor.
/// Assign this component to Grabbable's one/two grab transformer slots.
/// </summary>
public class MultiAxisRotateTransformer : GrabFreeTransformer, ITransformer
{
    [Serializable]
    public class AxisAnchor
    {
        [Tooltip("Orbit the anchor when this rotation axis changes. Otherwise rotate in place.")]
        public bool useAnchor;
        public Transform anchor;
    }

    [Header("Per-axis Anchors (parent-local rotation axes)")]
    [Tooltip("Rotation limits are configured above in Rotation Constraints. Position and Scale Constraints are ignored.")]
    [SerializeField] private AxisAnchor xAxis = new AxisAnchor();
    [SerializeField] private AxisAnchor yAxis = new AxisAnchor();
    [SerializeField] private AxisAnchor zAxis = new AxisAnchor();

    private IGrabbable grabbable;
    private Transform target;
    private bool transforming;
    private int grabCount;

    // SDK methods are non-virtual; reimplement the interface used by Grabbable.
    public new void Initialize(IGrabbable grabbable)
    {
        EndTransform();
        this.grabbable = grabbable;
        target = grabbable.Transform;
        base.Initialize(grabbable);
    }

    public new void BeginTransform()
    {
        EndTransform();
        if (grabbable == null || grabbable.GrabPoints.Count == 0) return;
        grabCount = grabbable.GrabPoints.Count;
        base.BeginTransform();
        transforming = true;
    }

    public new void UpdateTransform()
    {
        if (!transforming) return;
        if (grabbable.GrabPoints.Count == 0)
        {
            EndTransform();
            return;
        }
        if (grabbable.GrabPoints.Count != grabCount) BeginTransform();

        Vector3 position = target.position;
        Vector3 scale = target.localScale;
        Vector3 before = target.localEulerAngles;
        Quaternion parentRotation = target.parent != null ? target.parent.rotation : Quaternion.identity;

        // Snapshot before the SDK temporarily moves the target, including anchors
        // that are children of it. External anchors are read again every update.
        Vector3 pivotX = GetPivot(xAxis);
        Vector3 pivotY = GetPivot(yAxis);
        Vector3 pivotZ = GetPivot(zAxis);

        base.UpdateTransform();
        Vector3 after = target.localEulerAngles;
        target.localScale = scale;

        // Unity Euler rotation is Y * X * Z. Replace Y, then X, then Z:
        // the X delta uses the NEW Y frame, and Z uses NEW Y and X.
        // Consequently, when all axes share one anchor, the combined orbit is
        // exactly finalRotation * inverse(previousRotation), not raw hand motion.
        Quaternion yFrame = parentRotation * Quaternion.AngleAxis(after.y, Vector3.up);
        Quaternion xFrame = yFrame * Quaternion.AngleAxis(after.x, Vector3.right);
        Orbit(yAxis, pivotY, parentRotation * Vector3.up,
            Mathf.DeltaAngle(before.y, after.y), ref position);
        Orbit(xAxis, pivotX, yFrame * Vector3.right,
            Mathf.DeltaAngle(before.x, after.x), ref position);
        Orbit(zAxis, pivotZ, xFrame * Vector3.forward,
            Mathf.DeltaAngle(before.z, after.z), ref position);

        // No anchor means no positional contribution from that axis.
        // Never apply the SDK's free hand translation or position constraints.
        target.position = position;
    }

    private static Vector3 GetPivot(AxisAnchor settings)
    {
        return settings != null && settings.useAnchor && settings.anchor != null
            ? settings.anchor.position : Vector3.zero;
    }

    private static void Orbit(AxisAnchor settings, Vector3 pivot, Vector3 worldAxis,
        float delta, ref Vector3 position)
    {
        if (settings == null || !settings.useAnchor || settings.anchor == null) return;
        position = pivot + Quaternion.AngleAxis(delta, worldAxis) * (position - pivot);
    }

    public new void EndTransform()
    {
        if (!transforming) return;
        base.EndTransform();
        transforming = false;
        grabCount = 0;
    }

    private void OnDisable() => EndTransform();
}
