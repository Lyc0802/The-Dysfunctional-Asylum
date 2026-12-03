using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class DoorImpactSetup
{
    const string Key="Asylum.DoorImpactTest";
    static DoorFloorImpact impact;
    static AudioSource source;
    static GameObject door;
    static int phase,lastFrame;
    static float began;
    static DoorImpactSetup() { EditorApplication.update+=Tick; }
    [MenuItem("Tools/Asylum/Configure Door Impact")]
    public static void Configure()
    {
        var scene=SceneManager.GetSceneByPath("Assets/Scenes/Test_traps.unity");
        bool openedHere=!scene.isLoaded;
        if(openedHere) scene=EditorSceneManager.OpenScene("Assets/Scenes/Test_traps.unity",OpenSceneMode.Additive);
        GameObject target=null; Collider floor=null;
        foreach(var root in scene.GetRootGameObjects()) foreach(var node in root.GetComponentsInChildren<Transform>(true))
        {
            if(node.name=="Door_self") target=node.gameObject;
            if(node.name=="floor") floor=node.GetComponent<Collider>();
        }
        if(target==null || floor==null) throw new Exception("Door_self/floor missing");
        var component=target.GetComponent<DoorFloorImpact>();
        if(component==null) component=target.AddComponent<DoorFloorImpact>();
        component.floorCollider=floor;
        component.impactClip=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SFX/impact-487673.mp3");
        if(component.impactClip==null) throw new Exception("Impact clip missing");
        var audio=target.GetComponent<AudioSource>(); audio.playOnAwake=false; audio.spatialBlend=1; audio.loop=false;
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        if(openedHere) EditorSceneManager.CloseScene(scene,true);
        Debug.Log("DOOR_IMPACT_SETUP_PASS");
    }
    public static void Run()
    {
        Configure();
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var floor=GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name="Floor"; floor.transform.position=Vector3.down*.1f; floor.transform.localScale=new Vector3(20,.2f,20);
        door=GameObject.CreatePrimitive(PrimitiveType.Cube); door.name="Impact test door"; door.transform.position=Vector3.up*2; door.transform.localScale=new Vector3(.5f,2,2);
        impact=door.AddComponent<DoorFloorImpact>(); impact.floorCollider=floor.GetComponent<Collider>();
        impact.impactClip=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SFX/impact-487673.mp3");
        EditorSceneManager.SaveScene(scene,"Assets/Scenes/DoorImpactTest.unity");
        SessionState.SetBool(Key,true); SessionState.SetFloat(Key+"Deadline",(float)EditorApplication.timeSinceStartup+90);
        EditorApplication.EnterPlaymode();
    }
    static void Check(bool ok,string message) { if(!ok) throw new Exception(message); }
    static void Tick()
    {
        if(!SessionState.GetBool(Key,false)) return;
        try
        {
            Check(EditorApplication.timeSinceStartup<SessionState.GetFloat(Key+"Deadline",0),"Door test timeout");
            if(!EditorApplication.isPlaying || Time.frameCount<4 || lastFrame==Time.frameCount) return;
            lastFrame=Time.frameCount;
            if(impact==null)
            {
                impact=UnityEngine.Object.FindFirstObjectByType<DoorFloorImpact>(); door=impact.gameObject; source=door.GetComponent<AudioSource>();
                Physics.SyncTransforms(); began=Time.time;
                Check(impact.VolumeForSpeed(.02f)==0,"Quiet threshold failed");
                Check(impact.VolumeForSpeed(.2f)<impact.VolumeForSpeed(.8f),"Speed did not increase volume");
                Check(Mathf.Approximately(impact.VolumeForSpeed(100),impact.maximumVolume),"Maximum volume cap failed");
            }
            if(phase==0)
            {
                // One-frame fast downward movement would tunnel through the floor
                // if tested only after applying the Transform change.
                door.transform.position=impact.ResolveMovement(Vector3.down*2,.1f); Physics.SyncTransforms();
                Check(Mathf.Abs(door.GetComponent<BoxCollider>().bounds.min.y)<.015f,"Door crossed floor");
                Check(source.isPlaying,"Impact did not start audio playback"); source.Stop(); phase=1;
            }
            else if(phase==1)
            {
                door.transform.position=impact.ResolveMovement(door.transform.position-Vector3.up,.1f);
                Check(!source.isPlaying,"Held contact retriggered impact");
                door.transform.position=impact.ResolveMovement(door.transform.position+Vector3.up,.1f); Physics.SyncTransforms();
                Check(!source.isPlaying,"Upward motion played impact"); phase=2;
            }
            else if(phase==2 && Time.time-began>.2f)
            {
                door.transform.position=impact.ResolveMovement(door.transform.position-Vector3.up*2,.5f); Physics.SyncTransforms();
                Check(source.isPlaying,"Lifting did not rearm next impact"); source.Stop();
                Debug.Log("DOOR_IMPACT_PLAY_VERIFY_PASS speed-volume curve, minimum threshold, volume cap, floor sweep, single contact, upward silence, lift rearm, AudioSource playback");
                SessionState.SetBool(Key,false); EditorApplication.Exit(0);
            }
        }
        catch(Exception error) { Debug.LogException(error); SessionState.SetBool(Key,false); EditorApplication.Exit(1); }
    }
}
