using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace Asylum.Enemies.Editor
{
    [InitializeOnLoad]
    public static class RockRoomVerification
    {
        const string Key="Asylum.RockRoomVerification";
        static EnemyPatrolDemo demo;
        static EnemyPatrolBrain second,outside;
        static RockTrapRoom room;
        static rock_fall fall;
        static Rope_Grab grab;
        static int phase,lastFrame,deaths,respawns;
        static float started;
        static readonly MethodInfo Wait=typeof(EnemyPatrolBrain).GetMethod("WaitAt",BindingFlags.Instance|BindingFlags.NonPublic);
        static RockRoomVerification() { EditorApplication.update+=Tick; }
        public static void Run()
        {
            ConfigureTraps(); FreddyEnemyBuilder.BuildAndVerify();
            SessionState.SetBool(Key,true); SessionState.SetFloat(Key+"Deadline",(float)EditorApplication.timeSinceStartup+150);
            EditorApplication.EnterPlaymode();
        }
        public static void ConfigureTraps()
        {
            const string prefabPath="Assets/Prefabs/Network/Traps/Rock_trap - Network.prefab";
            var root=PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                if(root.GetComponent<RockTrapRoom>()==null)
                { root.AddComponent<RockTrapRoom>(); PrefabUtility.SaveAsPrefabAsset(root,prefabPath); }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            var scene=EditorSceneManager.OpenScene("Assets/Scenes/Test_traps.unity",OpenSceneMode.Additive);
            bool changed=false;
            foreach(var parent in scene.GetRootGameObjects()) foreach(var node in parent.GetComponentsInChildren<Transform>(true))
            {
                if(!node.name.StartsWith("Rock_trap",StringComparison.Ordinal) || node.GetComponent<RockTrapRoom>()!=null) continue;
                if(node.GetComponentInChildren<rock_fall>(true)==null && node.GetComponentInChildren<NetworkRockFall>(true)==null) continue;
                node.gameObject.AddComponent<RockTrapRoom>(); changed=true;
            }
            if(changed) EditorSceneManager.SaveScene(scene);
            EditorSceneManager.CloseScene(scene,true); AssetDatabase.SaveAssets();
        }
        static void Check(bool ok,string text) { if(!ok) throw new Exception(text); }
        static void At(EnemyPatrolBrain brain,int id)
        {
            Check(brain.GetComponent<NavMeshAgent>().Warp(demo.points[id-1].transform.position),"Warp failed");
            Wait.Invoke(brain,new object[]{demo.points[id-1]});
        }
        static void Count(EnemyPatrolBrain brain)
        {
            var life=brain.GetComponent<EnemyDeathRespawn>(); Check(life!=null,"Missing death lifecycle");
            life.onDeath.AddListener(()=>deaths++); life.onRespawn.AddListener(()=>respawns++);
        }
        static void CreateTrap()
        {
            var root=new GameObject("Test Rock_trap"); root.SetActive(false); room=root.AddComponent<RockTrapRoom>(); room.roomId=2;
            var rock=new GameObject("Rock"); rock.transform.SetParent(root.transform); rock.transform.position=new Vector3(0,1,18);
            var rope=new GameObject("rock_rope"); rope.transform.SetParent(root.transform); rope.transform.position=new Vector3(0,3,18); rope.transform.localScale=new Vector3(.1f,2,.1f);
            var handle=new GameObject("Handle"); handle.transform.SetParent(root.transform);
            grab=handle.AddComponent<Rope_Grab>(); grab.Rock=rock; grab.rock_rope=rope; grab.This_rope=handle;
            var trigger=new GameObject("Trigger"); trigger.transform.SetParent(root.transform); fall=trigger.AddComponent<rock_fall>(); fall.ropeGrab=grab;
            fall.secondsPerLiftedMeter=.05f; fall.fallSpeed=12;
            root.SetActive(true);
        }
        static void Tick()
        {
            if(!SessionState.GetBool(Key,false)) return;
            try
            {
                Check(EditorApplication.timeSinceStartup<SessionState.GetFloat(Key+"Deadline",0),"Rock test real-time timeout");
                if(!EditorApplication.isPlaying || Time.frameCount<5 || lastFrame==Time.frameCount) return;
                lastFrame=Time.frameCount;
                if(demo==null)
                {
                    demo=UnityEngine.Object.FindFirstObjectByType<EnemyPatrolDemo>(); demo.player.alive=false; Time.timeScale=5;
                    foreach(var point in demo.points) point.baseWaitSeconds=30;
                    second=UnityEngine.Object.Instantiate(demo.enemy.gameObject).GetComponent<EnemyPatrolBrain>();
                    outside=UnityEngine.Object.Instantiate(demo.enemy.gameObject).GetComponent<EnemyPatrolBrain>();
                    CreateTrap(); started=Time.time; return;
                }
                Check(Time.time-started<30,"Rock test phase timeout "+phase);
                if(phase==0)
                {
                    At(demo.enemy,2); At(second,2); At(outside,3); Count(demo.enemy); Count(second); Count(outside);
                    // Exercise cancellation of a running custom action during death.
                    Check(second.TryStartAction("Attack"),"Could not arrange active action");
                    grab.MoveRock(1); fall.Set_timer(); phase=1;
                }
                else if(phase==1 && deaths>0)
                {
                    Check(deaths==2 && respawns==2,"Timeout did not kill/respawn exactly both room victims");
                    Check(demo.enemy.CurrentRoom==1 && second.CurrentRoom==1 && second.Action!=EnemyAction.Custom,"Victims not teleported/reset");
                    Check(outside.CurrentRoom==3,"Outside-room enemy was affected"); phase=2;
                }
                else if(phase==2 && !fall.IsFalling)
                {
                    Check(deaths==2,"One fall fired death multiple times");
                    Check(grab.LiftedHeight==0 && fall.RemainingCooldownSeconds>0,"Landing/cooldown changed");
                    At(demo.enemy,2); At(second,2); At(outside,3);
                    fall.cooldownSeconds=0; phase=3;
                    // Build a second trigger to avoid waiting out the first cooldown.
                    CreateTrap(); fall.secondsPerLiftedMeter=100; grab.MoveRock(1); fall.Set_timer();
                    var intruder=new GameObject("Intruder").AddComponent<BoxCollider>();
                    typeof(rock_fall).GetMethod("OnTriggerEnter",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(fall,new object[]{intruder});
                    Check(deaths==4 && respawns==4 && fall.IsFalling,"Collider trigger did not use room-death path");
                    // Manual callback represents one trigger delivery; duplicate delivery must be harmless.
                    typeof(rock_fall).GetMethod("OnTriggerEnter",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(fall,new object[]{intruder});
                    Check(deaths==4,"Duplicate trigger caused duplicate death");
                    room.roomId=0;
                    Check(room.TriggerRoomDeaths(Vector3.up*10000)==0,"A fall outside a room must not kill corridor actors");
                    At(demo.enemy,2); At(second,2);
                    Check(room.TriggerRoomDeaths(demo.points[1].transform.position)==2,"Auto-detected room did not kill both victims");
                    Debug.Log("ROCK_ROOM_VERIFY_PASS timeout and collider activation, all room victims, outside-room exclusion, action cancellation, immediate respawn, once-per-fall, cooldown, unassigned room");
                    SessionState.SetBool(Key,false); EditorApplication.Exit(0);
                }
            }
            catch(Exception error) { Debug.LogException(error); SessionState.SetBool(Key,false); EditorApplication.Exit(1); }
        }
    }
}
