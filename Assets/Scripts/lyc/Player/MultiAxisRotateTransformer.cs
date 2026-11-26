using System;
using UnityEngine;
using Oculus.Interaction;

public class MultiAxisRotateTransformer : MonoBehaviour, ITransformer
{
    [Serializable]
    public class AxisSettings
    {
        public bool enabled = false;
        public bool useLocal = true;
        public Transform pivot;
        public float minAngle = -45f;
        public float maxAngle = 45f;

        [NonSerialized] public float angle;
    }

    [Header("Rotation Constraints")]
    [SerializeField] private AxisSettings xAxis = new AxisSettings();
    [SerializeField] private AxisSettings yAxis = new AxisSettings();
    [SerializeField] private AxisSettings zAxis = new AxisSettings();

    [Header("Debug")]
    [SerializeField] private bool debugMode;
    [SerializeField] private Vector3 debugAngles;

    private IGrabbable grabbable;
    private Transform target;
    private Vector3 previousGrabDirection;
    private Vector3 initialLocalPosition;
    private Quaternion initialLocalRotation;
    private bool isTransforming;

    public void Initialize(IGrabbable grabbable)
    {
        this.grabbable = grabbable;
        target = grabbable.Transform;

        initialLocalPosition = target.localPosition;
        initialLocalRotation = target.localRotation;

        xAxis.angle = 0f;
        yAxis.angle = 0f;
        zAxis.angle = 0f;
    }

    private void LateUpdate()
    {
        if (!debugMode || target == null) return;

        SetAxisAngle(xAxis, debugAngles.x);
        SetAxisAngle(yAxis, debugAngles.y);
        SetAxisAngle(zAxis, debugAngles.z);

        ApplyTransform();
    }

    public void BeginTransform()
    {
        if (grabbable.GrabPoints.Count < 2) return;

        previousGrabDirection = grabbable.GrabPoints[1].position - grabbable.GrabPoints[0].position;
        isTransforming = true;
    }

    public void UpdateTransform()
    {
        if (debugMode || !isTransforming || grabbable.GrabPoints.Count < 2) return;

        Vector3 currentGrabDirection = grabbable.GrabPoints[1].position - grabbable.GrabPoints[0].position;

        UpdateAxis(yAxis, Vector3.up, currentGrabDirection);
        UpdateAxis(xAxis, Vector3.right, currentGrabDirection);
        UpdateAxis(zAxis, Vector3.forward, currentGrabDirection);

        ApplyTransform();

        previousGrabDirection = currentGrabDirection;
        debugAngles = new Vector3(xAxis.angle, yAxis.angle, zAxis.angle);
    }

    private void UpdateAxis(AxisSettings settings, Vector3 axis, Vector3 currentGrabDirection)
    {
        if (!settings.enabled) return;

        Vector3 rotationAxis = settings.useLocal ? target.TransformDirection(axis) : axis;

        Vector3 from = Vector3.ProjectOnPlane(previousGrabDirection, rotationAxis);
        Vector3 to = Vector3.ProjectOnPlane(currentGrabDirection, rotationAxis);

        if (from.sqrMagnitude < 0.0004f || to.sqrMagnitude < 0.0004f) return;

        float deltaAngle = Vector3.SignedAngle(from, to, rotationAxis);
        SetAxisAngle(settings, settings.angle + deltaAngle);
    }

    private void SetAxisAngle(AxisSettings settings, float angle)
    {
        settings.angle = settings.enabled ? Mathf.Clamp(angle, settings.minAngle, settings.maxAngle) : 0f;
    }

    private void ApplyTransform()
    {
        Quaternion parentRotation = target.parent != null ? target.parent.rotation : Quaternion.identity;
        Quaternion localRotation = initialLocalRotation;
        Vector3 position = target.parent != null ? target.parent.TransformPoint(initialLocalPosition) : initialLocalPosition;

        ApplyAxis(yAxis, Vector3.up, parentRotation, ref localRotation, ref position);
        ApplyAxis(xAxis, Vector3.right, parentRotation, ref localRotation, ref position);
        ApplyAxis(zAxis, Vector3.forward, parentRotation, ref localRotation, ref position);

        target.position = position;
        target.localRotation = localRotation;
    }

    private void ApplyAxis(AxisSettings settings, Vector3 axis, Quaternion parentRotation, ref Quaternion localRotation, ref Vector3 position)
    {
        if (!settings.enabled) return;

        Vector3 worldAxis = settings.useLocal ? parentRotation * localRotation * axis : axis;

        if (settings.pivot != null)
        {
            Vector3 pivotPosition = settings.pivot.position;
            Quaternion orbitRotation = Quaternion.AngleAxis(settings.angle, worldAxis);
            position = pivotPosition + orbitRotation * (position - pivotPosition);
        }

        if (settings.useLocal)
        {
            localRotation *= Quaternion.AngleAxis(settings.angle, axis);
        }
        else
        {
            Vector3 parentAxis = Quaternion.Inverse(parentRotation) * axis;
            localRotation = Quaternion.AngleAxis(settings.angle, parentAxis) * localRotation;
        }
    }

    public void EndTransform()
    {
        isTransforming = false;
    }
}