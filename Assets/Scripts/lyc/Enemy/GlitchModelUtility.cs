using UnityEngine;

namespace Asylum.Enemies
{
    public static class GlitchModelUtility
    {
        public static GameObject Create(Transform parent, PCPlayerCharacter character = PCPlayerCharacter.Glitch)
        {
            var set = Resources.Load<CharacterModelSet>("CharacterModels");
            var entry = set != null ? set.Find(character) : null;
            if (entry == null || entry.model == null)
                throw new System.InvalidOperationException("CharacterModels is missing the " + character + " model.");
            GameObject model;
#if UNITY_EDITOR
            if (!Application.isPlaying) model = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(entry.model, parent);
            else
#endif
                model = Object.Instantiate(entry.model, parent);
            model.name = character + " model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.Euler(0, entry.yawOffset, 0);
            model.transform.localScale = Vector3.one;
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (var animator in model.GetComponentsInChildren<Animator>(true)) animator.applyRootMotion = false;
            foreach (var node in model.GetComponentsInChildren<Transform>(true)) node.gameObject.layer = parent.gameObject.layer;
            var renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) { Object.DestroyImmediate(model); throw new System.InvalidOperationException(character + " model has no renderers."); }
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            model.transform.localScale *= entry.height / Mathf.Max(.001f, bounds.size.y);
            bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            var origin = parent.position;
            model.transform.position += new Vector3(origin.x - bounds.center.x, origin.y - bounds.min.y, origin.z - bounds.center.z);
            return model;
        }
    }
}
