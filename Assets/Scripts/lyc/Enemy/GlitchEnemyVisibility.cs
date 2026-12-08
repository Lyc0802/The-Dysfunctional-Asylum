using System.Collections.Generic;
using UnityEngine;

namespace Asylum.Enemies
{
    [RequireComponent(typeof(EnemyPatrolBrain))]
    public class GlitchEnemyVisibility : MonoBehaviour
    {
        private EnemyPatrolBrain brain;
        private readonly List<Renderer> hiddenByUs = new List<Renderer>();
        private bool hidden;
        private void Awake() => brain = GetComponent<EnemyPatrolBrain>();

        private void LateUpdate()
        {
            bool casting = brain.Action == EnemyAction.Custom &&
                (brain.CurrentActionId == "Backstab" || brain.captureAction != null && brain.CurrentActionId == brain.captureAction.ActionId);
            SetHidden(casting && GlitchBackstabSkill.AIJumpscareActive ||
                !casting && GlitchMonitorVisibility.HidesGlitchFromLocalViewer());
        }
        private void SetHidden(bool value)
        {
            if (hidden == value) return;
            hidden = value;
            if (value)
            {
                foreach (var renderer in GetComponentsInChildren<Renderer>(true))
                    if (renderer.enabled) { hiddenByUs.Add(renderer); renderer.enabled = false; }
            }
            else
            {
                foreach (var renderer in hiddenByUs) if (renderer != null) renderer.enabled = true;
                hiddenByUs.Clear();
            }
        }
        private void OnDisable() => SetHidden(false);
    }
}
