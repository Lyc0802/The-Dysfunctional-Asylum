using System;
using UnityEngine;
using UnityEngine.AI;
using UnityEditor;

namespace Asylum.Enemies.Editor
{
    public static class FreddyEnemyBuilder
    {
        public const string PrefabPath="Assets/Prefabs/Enemies/FreddyEnemy.prefab";
        [MenuItem("Tools/Asylum/Create Freddy Enemy Test Scene")]
        public static void CreateScene()
        {
            if(!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildAndVerify();
        }
        public static void BuildAndVerify()
        {
            ConfigurePlayerNoise();
            BuildPrefab();
            EnemyPatrolDemoBuilder.BuildScene("Assets/Scenes/FreddyEnemyTest.unity",demo=>
            {
                var previous=demo.enemy;
                var actor=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
                actor.transform.SetParent(demo.transform,false); actor.transform.position=previous.transform.position;
                var brain=actor.GetComponent<EnemyPatrolBrain>(); brain.points=demo.points; brain.spawnPoint=demo.points[0];
                demo.enemy=brain; UnityEngine.Object.DestroyImmediate(previous.gameObject);
            });
            Debug.Log("FREDDY_ENEMY_BUILD_PASS prefab="+PrefabPath);
        }
        private static void ConfigurePlayerNoise()
        {
            const string path="Assets/Prefabs/Network/MultiModePlayer.prefab";
            var player=PrefabUtility.LoadPrefabContents(path);
            try
            {
                bool changed=false;
                var target=player.GetComponent<EnemyTarget>();
                if(target==null) { target=player.AddComponent<EnemyTarget>(); changed=true; }
                if(player.GetComponent<PlayerMovementNoise>()==null)
                {
                    player.AddComponent<PlayerMovementNoise>();
                    changed=true;
                }
                var noise=player.GetComponent<PlayerMovementNoise>();
                if(noise.owner!=target) { noise.owner=target; changed=true; }
                if(changed) PrefabUtility.SaveAsPrefabAsset(player,path);
            }
            finally { PrefabUtility.UnloadPrefabContents(player); }
        }
        public static void BuildPrefab()
        {
            if(!AssetDatabase.IsValidFolder("Assets/Prefabs/Enemies")) AssetDatabase.CreateFolder("Assets/Prefabs","Enemies");
            var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Monsters/freddy-fazbear.fbx");
            var controller=AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Models/Monsters/New Animator Controller.controller");
            if(source==null || controller==null) throw new Exception("Freddy model/controller not found");
            var root=new GameObject("FreddyEnemy");
            try
            {
                var model=(GameObject)PrefabUtility.InstantiatePrefab(source); model.name="Freddy model"; model.transform.SetParent(root.transform,false);
                var renderers=model.GetComponentsInChildren<Renderer>();
                if(renderers.Length==0) throw new Exception("Freddy has no renderers");
                Bounds bounds=renderers[0].bounds; foreach(var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                if(bounds.size.y<.001f) throw new Exception("Invalid Freddy model bounds");
                model.transform.localScale*=1.8f/bounds.size.y;
                bounds=renderers[0].bounds; foreach(var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                model.transform.localPosition-=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
                foreach(var node in root.GetComponentsInChildren<Transform>(true)) node.gameObject.layer=2;
                var animator=model.GetComponentInChildren<Animator>();
                if(animator==null) animator=model.AddComponent<Animator>();
                animator.runtimeAnimatorController=controller; animator.applyRootMotion=false;
                if(animator.avatar==null || !animator.avatar.isValid || !animator.avatar.isHuman) throw new Exception("Freddy humanoid avatar is invalid");
                var capsule=root.AddComponent<CapsuleCollider>(); capsule.height=1.8f; capsule.radius=.35f; capsule.center=Vector3.up*.9f;
                var body=root.AddComponent<Rigidbody>(); body.isKinematic=true; body.useGravity=false;
                var agent=root.AddComponent<NavMeshAgent>(); agent.radius=.35f; agent.height=1.8f; agent.baseOffset=0; agent.acceleration=12; agent.angularSpeed=240;
                var brain=root.AddComponent<EnemyPatrolBrain>(); brain.walkSpeed=3; brain.ventSpeed=3;
                var eye=new GameObject("Eyes"); eye.transform.SetParent(root.transform,false); eye.transform.localPosition=Vector3.up*1.55f; eye.layer=2; brain.eye=eye.transform;
                var adapter=root.AddComponent<FreddyEnemy>(); adapter.animator=animator;
                var attack=root.AddComponent<FreddyCaptureAction>(); attack.ActionId="Attack"; attack.animator=animator; attack.animationTrigger="attack"; attack.duration=1;
                brain.captureAction=attack;
                PrefabUtility.SaveAsPrefabAsset(root,PrefabPath);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
