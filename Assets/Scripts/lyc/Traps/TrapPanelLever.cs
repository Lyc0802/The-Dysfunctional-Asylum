using Oculus.Interaction;
using UnityEngine;

/// <summary>Fixed pivot, local X rotation only. Pull the knob up/down to change state.</summary>
[DisallowMultipleComponent]
public class TrapPanelLever : MonoBehaviour, ITransformer
{
    public TrapPanelControl control;
    public Transform pivot;
    [Range(10, 70)] public float travelAngle = 35;
    private IGrabbable grabbable;
    private float angle, previousInput;
    private bool held;
    public void Initialize(IGrabbable value) => grabbable = value;
    private float InputAngle()
    {
        // Average both hands so changing hand count cannot snap a lever to another axis.
        Vector3 point = Vector3.zero;
        foreach (var pose in grabbable.GrabPoints) point += pose.position;
        point /= grabbable.GrabPoints.Count;
        Vector3 local = pivot.parent.InverseTransformPoint(point) - pivot.localPosition;
        return Mathf.Atan2(local.y, Mathf.Max(.025f, -local.z)) * Mathf.Rad2Deg;
    }
    public void BeginTransform()
    {
        held = grabbable != null && grabbable.GrabPoints.Count > 0;
        if (!held) return;
        // Rebase when hands change without snapping an in-progress pull to an endpoint.
        angle = Mathf.Clamp(Mathf.DeltaAngle(0, pivot.localEulerAngles.x), -travelAngle, travelAngle);
        previousInput = InputAngle();
    }
    public void UpdateTransform()
    {
        if (!held || grabbable.GrabPoints.Count == 0) return;
        float input = InputAngle();
        angle = Mathf.Clamp(angle + Mathf.DeltaAngle(previousInput, input), -travelAngle, travelAngle);
        previousInput = input;
        pivot.localRotation = Quaternion.Euler(angle, 0, 0);
        if (angle > travelAngle * .3f && !control.LeverUp) control.SetLeverUp(true);
        else if (angle < -travelAngle * .3f && control.LeverUp) control.SetLeverUp(false);
    }
    public void EndTransform() => held = false;
    private void LateUpdate()
    {
        if (!held && pivot != null && control != null)
            pivot.localRotation = Quaternion.Euler(control.LeverUp ? travelAngle : -travelAngle, 0, 0);
    }
    private void OnDisable() => held = false;
}
