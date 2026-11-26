using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace Asylum.Enemies.Editor
{
    [InitializeOnLoad]
    public static class EnemyNoisePlayVerification
    {
        const string Key="Asylum.NoiseVerification";
        static EnemyPatrolDemo demo;
        static PlayerMovementNoise sound,near;
        static GameObject wall;
        static int stage,lastFrame;
        static float began,yawStart,minYaw,maxYaw;
        static bool sawLastHeard;
        static bool animateSound=true;
        static Vector3 soundCenter,searchPosition,ventMemory;
        static readonly MethodInfo Wait=typeof(EnemyPatrolBrain).GetMethod("WaitAt",BindingFlags.NonPublic|BindingFlags.Instance);
        static readonly MethodInfo Search=typeof(EnemyPatrolBrain).GetMethod("BeginSearch",BindingFlags.NonPublic|BindingFlags.Instance);
        static EnemyNoisePlayVerification() { EditorApplication.update+=Tick; }
        public static void Run()
        {
            FreddyEnemyBuilder.BuildAndVerify();
            SessionState.SetBool(Key,true);
            SessionState.SetFloat(Key+"Deadline",(float)EditorApplication.timeSinceStartup+150);
            EditorApplication.EnterPlaymode();
        }
        public static void RunRegression()
        {
            EnemyPatrolDemoBuilder.BuildAndVerify();
            EnemyPatrolPlayVerification.RunFreddy();
        }
        static void Check(bool ok,string message) { if(!ok) throw new Exception(message); }
        static void Next(int next) { Debug.Log("NOISE_STAGE_PASS "+stage); stage=next; began=Time.time; }
        static void AtRoom2()
        {
            var brain=demo.enemy; var agent=brain.GetComponent<NavMeshAgent>();
            agent.enabled=true; Check(agent.Warp(demo.points[1].transform.position),"Warp failed");
            brain.transform.rotation=Quaternion.identity; Wait.Invoke(brain,new object[]{demo.points[1]});
        }
        static void PlacePlayer(bool alive,bool nearSearch=false)
        {
            var controller=demo.player.GetComponent<CharacterController>(); controller.enabled=false;
            demo.player.transform.position=demo.points[1].transform.position+Vector3.right*2+Vector3.up*1.2f+(nearSearch ? Vector3.forward*2 : Vector3.zero);
            controller.enabled=true; controller.Move(Vector3.down*.4f); demo.player.alive=alive;
            Physics.SyncTransforms();
        }
        static void Tick()
        {
            if(!SessionState.GetBool(Key,false)) return;
            try
            {
                Check(EditorApplication.timeSinceStartup<SessionState.GetFloat(Key+"Deadline",0),"Noise test wall-time timeout");
                if(!EditorApplication.isPlaying || Time.frameCount<5 || lastFrame==Time.frameCount) return;
                lastFrame=Time.frameCount;
                if(demo==null)
                {
                    demo=UnityEngine.Object.FindFirstObjectByType<EnemyPatrolDemo>(); Check(demo!=null,"Missing demo"); Time.timeScale=5;
                    demo.player.GetComponent<PlayerMovementNoise>().enabled=false; demo.player.alive=false;
                    demo.points[1].baseWaitSeconds=30; demo.enemy.disableOnDeparture=false;
                    sound=new GameObject("Test scooter/wheelchair sound").AddComponent<PlayerMovementNoise>(); sound.minimumMoveSpeed=.001f;
                    near=new GameObject("Test nearer sound").AddComponent<PlayerMovementNoise>(); near.minimumMoveSpeed=.001f; near.enabled=false;
                    soundCenter=demo.points[1].transform.position+Vector3.forward*3;
                    sound.transform.position=soundCenter; sound.ResetTracking(); AtRoom2(); began=Time.time;
                    wall=GameObject.CreatePrimitive(PrimitiveType.Cube); wall.transform.position=demo.points[1].transform.position+Vector3.forward*1.5f+Vector3.up*1.5f;
                    wall.transform.localScale=new Vector3(2,3,.15f); Physics.SyncTransforms();
                }
                var brain=demo.enemy; var agentNow=brain.GetComponent<NavMeshAgent>();
                Check(Time.time-began<50,"Noise stage "+stage+" timed out: "+brain.Action);
                if(sound.enabled && animateSound) sound.transform.position=soundCenter+Vector3.right*(Mathf.Sin(Time.time*2)*.05f);
                if(near.enabled) near.transform.position=demo.points[1].transform.position+Vector3.right*(.6f+Mathf.Sin(Time.time*2)*.02f);
                switch(stage)
                {
                    case 0:
                        if(Time.time-began>.5f)
                        {
                            Check(sound.IsAudible && Mathf.Approximately(sound.Radius,1),"Wheelchair movement/radius missing");
                            Check(brain.Action==EnemyAction.Waiting,"Wheelchair heard beyond 1m");
                            Check(Physics.Linecast(brain.eye.position,sound.Position+Vector3.up,brain.obstructionMask,QueryTriggerInteraction.Ignore),"Occlusion fixture has no wall");
                            sound.transport=PlayerTransport.ElectricScooter; Next(1);
                        } break;
                    case 1:
                        if(brain.Action==EnemyAction.NoiseChase)
                        {
                            Check(Mathf.Approximately(sound.Radius,5),"Scooter radius incorrect");
                            Check(Vector3.Distance(brain.LastHeardPosition,sound.Position)<.2f,"Noise location not updated");
                            AtRoom2(); near.enabled=true; Next(2);
                        } break;
                    case 2:
                        if(brain.Action==EnemyAction.NoiseChase && Vector3.Distance(brain.LastHeardPosition,near.Position)<.15f)
                        {
                            Check(PlayerMovementNoise.NearestAudible(brain.transform.position)==near,"Nearest audible source not chosen");
                            near.enabled=false; Next(3);
                        } break;
                    case 3:
                        if(brain.Action==EnemyAction.NoiseChase && Vector3.Distance(brain.LastHeardPosition,sound.Position)<.2f)
                        { AtRoom2(); brain.transform.rotation=Quaternion.LookRotation(Vector3.right); PlacePlayer(true); Next(4); } break;
                    case 4:
                        if(brain.Action==EnemyAction.Chase)
                        {
                            Check(Vector3.Distance(brain.LastSeenPosition,demo.player.NavigationPosition)<.1f,"Vision did not own pursuit");
                            // This temporary wall only tests hearing/vision occlusion; it
                            // was not baked into the navigation fixture.
                            wall.SetActive(false);
                            sound.enabled=false; demo.player.alive=false; Next(5);
                        } break;
                    case 5:
                        if(brain.Action==EnemyAction.Searching)
                        {
                            yawStart=brain.transform.eulerAngles.y; minYaw=maxYaw=0; searchPosition=brain.transform.position;
                            Check(agentNow.isStopped && !agentNow.updateRotation,"Search navigation still turning/moving"); Next(6);
                        } break;
                    case 6:
                        if(brain.Action==EnemyAction.Searching)
                        {
                            float yaw=Mathf.DeltaAngle(yawStart,brain.transform.eulerAngles.y); minYaw=Mathf.Min(minYaw,yaw); maxYaw=Mathf.Max(maxYaw,yaw);
                            Check(Vector3.Distance(searchPosition,brain.transform.position)<.05f,"Search moved away from last known location: "+searchPosition+" -> "+brain.transform.position);
                        }
                        else
                        {
                            Check(Time.time-began>=2.9f && Time.time-began<=5.3f,"Search duration outside 3-5 seconds");
                            Check(minYaw< -20 && maxYaw>20,"Search did not scan both left and right");
                            Check(agentNow.updateRotation,"Search did not restore agent rotation");
                            AtRoom2(); Search.Invoke(brain,null); sound.enabled=true; Next(7);
                        } break;
                    case 7:
                        if(brain.Action==EnemyAction.NoiseChase)
                        {
                            Check(agentNow.updateRotation,"Hearing did not restore navigation rotation");
                            animateSound=false; ventMemory=sound.Position; Next(10);
                        } break;
                    case 10:
                        sawLastHeard|=brain.Action==EnemyAction.LastHeard;
                        if(brain.Action==EnemyAction.Searching)
                        {
                            Check(sawLastHeard && !sound.IsAudible && Vector3.Distance(brain.LastHeardPosition,ventMemory)<.01f,"Stopped noise did not retain last heard position");
                            Check(NavMesh.SamplePosition(ventMemory,out var goal,1,agentNow.areaMask),"Last heard position has no navigation projection");
                            Check(Vector3.Distance(brain.transform.position,goal.position)<=brain.arrivalTolerance+.1f,"Did not reach last heard navigation location before searching: "+brain.transform.position+" -> "+goal.position);
                            // Put the target inside the room and within the actual scan
                            // sweep; let the scan discover it without forcing rotation.
                            PlacePlayer(true,true); Next(11);
                        } break;
                    case 11:
                        if(brain.Action==EnemyAction.Chase)
                        {
                            Check(agentNow.updateRotation,"Vision did not interrupt search cleanly"); demo.player.alive=false;
                            Check(agentNow.Warp(demo.points[10].transform.position),"Vent warp failed"); demo.points[10].baseWaitSeconds=0;
                            Wait.Invoke(brain,new object[]{demo.points[10]}); Next(8);
                        } break;
                    case 8:
                        if(brain.Action==EnemyAction.Vent)
                        { animateSound=true; sound.enabled=true; soundCenter=brain.transform.position+Vector3.right*.5f; ventMemory=brain.LastHeardPosition; Next(9); } break;
                    case 9:
                        soundCenter=brain.transform.position+Vector3.right*.5f;
                        if(Time.time-began>.4f)
                        {
                            Check(brain.Action==EnemyAction.Vent,"Noise interrupted vent");
                            Check(brain.LastHeardPosition==ventMemory,"Noise updated memory inside vent");
                            sound.enabled=false; near.enabled=false;
                            Debug.Log("NOISE_PLAY_VERIFY_PASS 1m/5m, moving-only, through-wall, nearest source, source switching, vision priority, 3-5s stationary search, left/right scan, hearing interruption, vent immunity; frames="+Time.frameCount);
                            SessionState.SetBool(Key,false); EditorApplication.Exit(0);
                        } break;
                }
            }
            catch(Exception error) { Debug.LogException(error); SessionState.SetBool(Key,false); EditorApplication.Exit(1); }
        }
    }
}
