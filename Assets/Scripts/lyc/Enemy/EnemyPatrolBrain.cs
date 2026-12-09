using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

namespace Asylum.Enemies
{
    public enum EnemyAction { Waiting, Patrol, Chase, LastSeen, ReturnToPoint, Vent, ReturnToSpawn, Departed, Custom, NoiseChase, LastHeard, Searching }

    [RequireComponent(typeof(NavMeshAgent),typeof(EnemyDeathRespawn))]
    public class EnemyPatrolBrain : MonoBehaviour
    {
        public EnemyPatrolPoint[] points;
        public EnemyPatrolPoint spawnPoint;
        [Header("Enemy type base values")]
        [Min(.01f)] public float walkSpeed = 2;
        [Min(.01f)] public float ventSpeed = 3;
        [Min(0)] public float ventWeight = 1;
        [Header("Difficulty (sampled once on start)")]
        [Range(0,20)] public int aiLevel = 1;
        [Min(.05f)] public float minimumWait = .25f;
        [Min(1)] public float maximumSpeedMultiplier = 2;
        [Tooltip("Reserved for future dynamic difficulty; currently has no effect.")]
        public float aggression;
        [Tooltip("Skip sight, hearing, pursuit and capture; keep patrol, vents and arrival actions.")]
        public bool ignorePlayers;
        [Header("Vision")]
        public Transform eye;
        [Min(.1f)] public float sightDistance = 45;
        [Range(1,360)] public float fieldOfView = 140;
        [Tooltip("Include walls and closed doors. Exclude enemy/player bodies.")]
        public LayerMask obstructionMask = 1;
        [Min(.05f)] public float visionInterval = .15f;
        [Min(.1f)] public float captureDistance = 1;
        [Header("Search at last known position")]
        [Min(0)] public float minimumSearchSeconds=3;
        [Min(0)] public float maximumSearchSeconds=5;
        [Range(0,180)] public float searchTurnAngle=60;
        [Min(0)] public float searchTurnSpeed=90;
        public Vector3 LastHeardPosition { get; private set; }
        [Header("Navigation")]
        [Min(.05f)] public float arrivalTolerance = .3f;
        [Min(.1f)] public float stuckSeconds = 5;
        [Min(.1f)] public float retrySeconds = 1;
        public UnityEvent onCapture = new UnityEvent();
        public UnityEvent onDeparted = new UnityEvent();
        public bool disableOnDeparture = true;
        [Header("Optional actions")]
        public EnemyActionState captureAction;
        [Tooltip("抵達點位時，以 (Effective AI Level + 5) / 40 的機率施放一次。出生、重生及終點離場不抽選。")]
        public EnemyActionState arrivalAction;
        [SerializeField] private string customActionId;
        public string CurrentActionId => action==EnemyAction.Custom && !string.IsNullOrEmpty(customActionId) ? customActionId : action.ToString();
        public NetworkEnemy NetworkView { get; internal set; }
        [SerializeField] private EnemyAction action;
        [SerializeField] private int currentRoom;
        public EnemyAction Action => action;
        public int CurrentRoom => currentRoom;
        public EnemyPatrolPoint CurrentPoint { get; private set; }
        public EnemyPatrolPoint TargetPoint { get; private set; }
        public Vector3 LastSeenPosition { get; private set; }
        public EnemyTarget CapturedTarget { get; private set; }

        private NavMeshAgent agent;
        private EnemyTarget target;
        private float speedMultiplier, waitMultiplier;
        private float waitUntil, nextVision, nextRepath, lastProgress, bestRemaining;
        private Vector3 progressPosition;
        private bool navigating, recovering;
        private int ventIndex;
        private EnemyPatrolPoint ventEntry;
        private Vector3 ventEntryAnchor, ventExitAnchor;
        private float ventEntryStillSince, ventExitStillSince = -1;
        private readonly List<EnemyPatrolPoint> options = new List<EnemyPatrolPoint>();
        private readonly List<Vector3> destinations = new List<Vector3>();
        private readonly List<float> weights = new List<float>();
        private NavMeshPath path;
        private Vector3 spawnPosition;
        private EnemyActionState activeAction;
        private bool returnAfterAction, pendingActionResume, endingAction;
        private float searchUntil;
        private float searchStarted;
        private Quaternion searchFacing;
        private bool searchTurning, savedUpdateRotation;
        private int baseAILevel, appliedAILevel = -1;
        private EnemyPatrolPoint actionResumePoint;
        public int BaseAILevel => baseAILevel;
        public int EffectiveAILevel => NetworkView != null && NetworkView.IsRemoteProxy ? NetworkView.EffectiveLevel : baseAILevel + EnemyAILevelBoost.Bonus;
        public float ArrivalSkillChance => Mathf.Clamp01((EffectiveAILevel + 5) / 40f);
        public bool CanRespawn => isActiveAndEnabled && agent!=null && path!=null && spawnPoint!=null && action!=EnemyAction.Departed;

        public bool RespawnAfterDeath()
        {
            if(!CanRespawn) return false;
            // Death supersedes an Attack/custom action and its return continuation.
            if(activeAction!=null) EndAction(true,false);
            if(!isActiveAndEnabled) return false;
            pendingActionResume=false; returnAfterAction=false;
            ventEntry=null; ventIndex=0;
            if(!agent.enabled) agent.enabled=true;
            LastSeenPosition=default; LastHeardPosition=default;
            ReturnToSpawn();
            return enabled && agent.isOnNavMesh;
        }

        public bool TryStartAction(string id)
        {
            EnemyActionState found=null;
            foreach(var state in GetComponents<EnemyActionState>())
            {
                if(state.ActionId!=id || !state.isActiveAndEnabled) continue;
                if(found!=null) return false; // Ambiguous IDs must not select arbitrarily.
                found=state;
            }
            return TryStartAction(found);
        }
        public bool TryStartAction(EnemyActionState state)
        {
            if(!isActiveAndEnabled || agent==null || !agent.enabled || !agent.isOnNavMesh ||
                activeAction!=null || endingAction || pendingActionResume || action==EnemyAction.Vent ||
                action==EnemyAction.Departed || action==EnemyAction.ReturnToSpawn) return false;
            return BeginAction(state,false);
        }
        private bool BeginAction(EnemyActionState state,bool returnToSpawn)
        {
            if(state==null || state.gameObject!=gameObject || !state.isActiveAndEnabled || !state.CanEnter(this)) return false;
            Stop(); target=null; returnAfterAction=returnToSpawn;
            activeAction=state; customActionId=state.ActionId; action=EnemyAction.Custom;
            try { state.Enter(this); }
            catch(System.Exception error) { Debug.LogException(error,this); EndAction(true,true); }
            return true;
        }
        public bool CancelAction()
        {
            if(activeAction==null) return false;
            EndAction(true,true); return true;
        }
        public bool TryMoveDuringAction(Vector3 destination)
        { return activeAction!=null && action==EnemyAction.Custom && Navigate(destination); }
        public bool ActionDestinationReached => activeAction!=null && Arrived();
        public bool TryCaptureNearby(EnemyTarget victim, EnemyActionState source)
        {
            if(!isActiveAndEnabled || agent==null || !agent.enabled || !agent.isOnNavMesh || pendingActionResume ||
                source==null || source.gameObject!=gameObject || !source.isActiveAndEnabled ||
                !CanCapture(victim) ||
                action==EnemyAction.Vent || action==EnemyAction.Departed || action==EnemyAction.ReturnToSpawn) return false;
            if(action==EnemyAction.Custom)
                return activeAction==source && TryCaptureDuringAction(victim);
            target=victim;
            CaptureTarget();
            return true;
        }
        public bool TryCaptureDuringAction(EnemyTarget victim)
        {
            if(activeAction==null || action!=EnemyAction.Custom || !CanCapture(victim)) return false;
            EndAction(false,false);
            pendingActionResume=false;
            actionResumePoint=null;
            if(!isActiveAndEnabled) return false;
            target=victim;
            CaptureTarget();
            return true;
        }
        private void EndAction(bool cancelled,bool resume)
        {
            var previous=activeAction; activeAction=null; customActionId="";
            endingAction=true;
            try { if(previous!=null) previous.Exit(this,cancelled); }
            catch(System.Exception error) { Debug.LogException(error,this); }
            finally { endingAction=false; }
            if(!resume || !isActiveAndEnabled) { pendingActionResume=true; return; }
            ResumeAfterAction();
        }
        private void ResumeAfterAction()
        {
            var point=actionResumePoint; actionResumePoint=null;
            if(returnAfterAction) ReturnToSpawn();
            else if(point!=null && !point.IsTerminal && EnemyRoomVolume.FindRoom(transform.position)==point.EntryRoom) WaitAt(point);
            else Recover();
        }
        private void OnDisable()
        {
            EndSearchTurn();
            if(activeAction!=null) { Stop(); EndAction(true,false); }
        }

        private void Start()
        {
            if (NetworkView != null && NetworkView.IsRemoteProxy) return;
            agent = GetComponent<NavMeshAgent>();
            path = new NavMeshPath();
            if (points == null || points.Length == 0 || spawnPoint == null)
            { Debug.LogError("Assign patrol points and spawn point.", this); enabled=false; return; }
            baseAILevel = Mathf.Clamp(aiLevel,0,20);
            RefreshDifficulty();
            agent.stoppingDistance = .1f;
            agent.autoTraverseOffMeshLink = false;
            var body = GetComponent<Rigidbody>(); if (body != null) body.isKinematic = true;
            spawnPosition = spawnPoint.transform.position;
            if (!agent.isOnNavMesh && NavMesh.SamplePosition(transform.position,out var hit,2,agent.areaMask)) agent.Warp(hit.position);
            if (!agent.isOnNavMesh) { Debug.LogError("Enemy is not on a baked NavMesh.",this); enabled=false; return; }
            currentRoom = EnemyRoomVolume.FindRoom(transform.position);
            ReturnToSpawn();
        }

        private EnemyPatrolPoint RoomPoint(int room)
        { foreach(var point in points) if(point != null && !point.IsVent && point.id==room) return point; return null; }

        private void Update()
        {
            if (NetworkView != null && NetworkView.IsRemoteProxy) return;
            if (action==EnemyAction.Departed) return;
            RefreshDifficulty();
            currentRoom = action==EnemyAction.Vent ? 0 : EnemyRoomVolume.FindRoom(transform.position);
            if (action==EnemyAction.Vent) { UpdateVent(); return; }
            if (!agent.enabled || !agent.isOnNavMesh) return;
            if(pendingActionResume)
            {
                pendingActionResume=false;
                ResumeAfterAction();
                return;
            }
            if(action==EnemyAction.Custom)
            {
                if(activeAction==null || !activeAction.isActiveAndEnabled) { EndAction(true,true); return; }
                var running=activeAction;
                try { if(running.Tick(this,Time.deltaTime) && activeAction==running) EndAction(false,true); }
                catch(System.Exception error) { Debug.LogException(error,this); EndAction(true,true); }
                return;
            }
            if (ignorePlayers && (action==EnemyAction.Chase || action==EnemyAction.LastSeen ||
                action==EnemyAction.NoiseChase || action==EnemyAction.LastHeard || action==EnemyAction.Searching))
            {
                LastSeenPosition=default; LastHeardPosition=default;
                Recover(); return;
            }
            if (!ignorePlayers && action!=EnemyAction.ReturnToSpawn && Time.time>=nextVision)
            {
                nextVision=Time.time+Mathf.Max(.05f,visionInterval);
                EnemyTarget visible = FindVisible();
                if (visible != null)
                {
                    target=visible; LastSeenPosition=visible.NavigationPosition;
                    if(action!=EnemyAction.Chase) { action=EnemyAction.Chase; nextRepath=0; }
                    if(Vector3.Distance(transform.position-Vector3.up*agent.baseOffset,visible.NavigationPosition)<=captureDistance)
                    { CaptureTarget(); return; }
                }
                else
                {
                    var heard=PlayerMovementNoise.NearestAudible(transform.position-Vector3.up*agent.baseOffset);
                    if(heard!=null)
                    {
                        target=null; LastHeardPosition=heard.Position;
                        if(action!=EnemyAction.NoiseChase) { action=EnemyAction.NoiseChase; nextRepath=0; }
                    }
                    else if(action==EnemyAction.Chase) { action=EnemyAction.LastSeen; nextRepath=0; }
                    else if(action==EnemyAction.NoiseChase) { action=EnemyAction.LastHeard; nextRepath=0; }
                }
            }
            if(action==EnemyAction.Chase || action==EnemyAction.LastSeen || action==EnemyAction.NoiseChase || action==EnemyAction.LastHeard)
            {
                if(Time.time>=nextRepath)
                {
                    nextRepath=Time.time+.25f;
                    Vector3 destination=action==EnemyAction.NoiseChase || action==EnemyAction.LastHeard ? LastHeardPosition : LastSeenPosition;
                    if(!Navigate(destination, false)) { BeginSearch(); return; }
                }
                if((action==EnemyAction.LastSeen || action==EnemyAction.LastHeard) && Arrived()) { BeginSearch(); return; }
            }
            if(action==EnemyAction.Searching)
            {
                float angle=Mathf.Clamp(searchTurnAngle,0,180);
                float yaw=angle>.001f ? Mathf.PingPong((Time.time-searchStarted)*Mathf.Max(0,searchTurnSpeed)+angle,angle*2)-angle : 0;
                transform.rotation=searchFacing*Quaternion.Euler(0,yaw,0);
                if(Time.time>=searchUntil) Recover();
                return;
            }
            if(navigating && Stuck())
            {
                if(action==EnemyAction.Chase || action==EnemyAction.LastSeen || action==EnemyAction.NoiseChase || action==EnemyAction.LastHeard) BeginSearch();
                else Recover();
                return;
            }
            if(action==EnemyAction.Waiting)
            {
                bool portalReady=recovering || CurrentPoint==null || !CurrentPoint.IsVent || !CurrentPoint.UsesPortals ||
                    PortalDwellComplete(CurrentPoint.entrancePortal,ref ventEntryAnchor,ref ventEntryStillSince);
                if(Time.time<waitUntil || !portalReady) return;
                if(recovering) { Recover(); return; }
                if(CurrentPoint.IsVent) BeginVent(); else ChooseNext();
            }
            else if((action==EnemyAction.Patrol || action==EnemyAction.ReturnToPoint || action==EnemyAction.ReturnToSpawn) && Arrived())
            {
                WaitAt(TargetPoint);
                TryArrivalSkill();
            }
        }

        private void RefreshDifficulty()
        {
            int level=EffectiveAILevel;
            if(level==appliedAILevel) return;
            float previousWait=waitMultiplier;
            speedMultiplier=Mathf.Min(Mathf.Max(1,maximumSpeedMultiplier),1+level*.08f);
            waitMultiplier=1/(1+level*.15f);
            if(action==EnemyAction.Waiting && previousWait>0 && waitUntil>Time.time)
                waitUntil=Time.time+(waitUntil-Time.time)*waitMultiplier/previousWait;
            agent.speed=Mathf.Max(.01f,walkSpeed)*speedMultiplier;
            appliedAILevel=level;
        }

        private void TryArrivalSkill()
        {
            float chance=ArrivalSkillChance;
            if(action!=EnemyAction.Waiting || CurrentPoint==null || CurrentPoint.IsTerminal || arrivalAction==null ||
                !arrivalAction.isActiveAndEnabled || arrivalAction.gameObject!=gameObject || !arrivalAction.CanEnter(this) ||
                chance<=0 || chance<1 && Random.value>=chance) return;
            actionResumePoint=CurrentPoint;
            if(!TryStartAction(arrivalAction)) actionResumePoint=null;
        }

        private void BeginSearch()
        {
            Stop(); target=null; action=EnemyAction.Searching;
            agent.velocity=Vector3.zero;
            searchStarted=Time.time; searchFacing=transform.rotation;
            savedUpdateRotation=agent.updateRotation; agent.updateRotation=false; searchTurning=true;
            float minimum=Mathf.Max(0,minimumSearchSeconds);
            searchUntil=Time.time+Random.Range(minimum,Mathf.Max(minimum,maximumSearchSeconds));
        }
        private void EndSearchTurn()
        {
            if(!searchTurning) return;
            if(agent!=null) agent.updateRotation=savedUpdateRotation;
            searchTurning=false;
        }

        private EnemyTarget FindVisible()
        {
            var room = RoomPoint(currentRoom);
            if(room==null) return null;
            EnemyTarget nearest=null; float best=float.PositiveInfinity;
            Vector3 origin=eye!=null ? eye.position : transform.position+Vector3.up*1.5f;
            Vector3 forward=eye!=null ? eye.forward : transform.forward;
            foreach(var player in EnemyTarget.Active)
            {
                if(!player.alive) continue;
                int playerRoom=player.CurrentRoom;
                if(playerRoom!=currentRoom && !room.IsAdjacentRoom(playerRoom)) continue;
                Vector3 delta=player.SightPosition-origin;
                if(delta.sqrMagnitude> sightDistance*sightDistance || delta.sqrMagnitude>=best) continue;
                if(Vector3.Angle(forward,delta)>fieldOfView*.5f) continue;
                if(Physics.Linecast(origin,player.SightPosition,obstructionMask,QueryTriggerInteraction.Ignore)) continue;
                best=delta.sqrMagnitude; nearest=player;
            }
            return nearest;
        }

        private bool CanCapture(EnemyTarget victim) => !ignorePlayers && victim!=null && victim.CanBeCaptured &&
            (captureAction==null || captureAction.CanCapture(victim));

        private void CaptureTarget()
        {
            if(!CanCapture(target)) return;
            // Change state first: event listeners may disable actors or update gameplay.
            var captured=target; target=null; Stop(); action=EnemyAction.ReturnToSpawn;
            CapturedTarget=captured;
            captured.Capture(); onCapture.Invoke();
            if(!BeginAction(captureAction,true)) ReturnToSpawn();
        }
        private void ReturnToSpawn()
        {
            CapturedTarget=null;
            actionResumePoint=null;
            Stop(); target=null;
            if(!agent.Warp(spawnPosition))
            {
                Debug.LogError("Cannot teleport enemy to spawn: ensure the spawn point is on the NavMesh.",this);
                enabled=false;
                return;
            }
            transform.rotation=spawnPoint.transform.rotation;
            if (NetworkView != null) NetworkView.Teleport();
            currentRoom=EnemyRoomVolume.FindRoom(transform.position);
            nextVision=0;
            returnAfterAction=false;
            pendingActionResume=false;
            WaitAt(spawnPoint);
        }
        private bool Reachable(Vector3 candidate, out Vector3 destination)
        {
            destination=default;
            if(!NavMesh.SamplePosition(candidate,out var hit,1,agent.areaMask)) return false;
            if(!agent.CalculatePath(hit.position,path) || path.status!=NavMeshPathStatus.PathComplete) return false;
            destination=hit.position; return true;
        }
        private bool Navigate(Vector3 destination, bool resetProgress=true)
        {
            EndSearchTurn();
            if(!Reachable(destination,out var sampled)) return false;
            agent.isStopped=false;
            if(!agent.SetDestination(sampled)) return false;
            if(!navigating || resetProgress) { progressPosition=transform.position; lastProgress=Time.time; bestRemaining=float.PositiveInfinity; }
            navigating=true; return true;
        }
        private bool Arrived() => navigating && !agent.pathPending && agent.pathStatus==NavMeshPathStatus.PathComplete && agent.remainingDistance<=Mathf.Max(arrivalTolerance,agent.stoppingDistance);
        private bool Stuck()
        {
            if(agent.pathPending) return Time.time-lastProgress>stuckSeconds;
            float remaining=agent.remainingDistance;
            if((transform.position-progressPosition).sqrMagnitude>.01f && remaining<bestRemaining-.03f)
            { lastProgress=Time.time; progressPosition=transform.position; bestRemaining=remaining; }
            return Time.time-lastProgress>Mathf.Max(.1f,stuckSeconds);
        }
        private void Stop() { EndSearchTurn(); navigating=false; if(agent.enabled && agent.isOnNavMesh) { agent.ResetPath(); agent.isStopped=true; } }
        private void WaitAt(EnemyPatrolPoint point)
        {
            Stop(); CurrentPoint=point; TargetPoint=null; recovering=false;
            if(point==null) { Recover(); return; }
            if(point.IsTerminal)
            {
                action=EnemyAction.Departed; onDeparted.Invoke();
                OfficeTrigger.TryWinForEnemy(this);
                if (NetworkView != null && NetworkView.IsNetworked) { NetworkView.Depart(); return; }
                if(disableOnDeparture) gameObject.SetActive(false);
                return;
            }
            action=EnemyAction.Waiting;
            waitUntil=Time.time+(point.baseWaitSeconds<=0 ? 0 : Mathf.Max(minimumWait,point.baseWaitSeconds*waitMultiplier));
            if(point.IsVent && point.UsesPortals)
            {
                ventEntryAnchor=transform.position; ventEntryStillSince=Time.time;
                if(agent.enabled && agent.isOnNavMesh) agent.velocity=Vector3.zero;
            }
        }
        private bool DestinationFor(EnemyPatrolPoint point,out Vector3 destination)
        {
            if (point.IsVent && point.UsesPortals)
            {
                destination = default;
                return point.AllowsTraversal(gameObject) && Reachable(point.entrancePortal.transform.position, out destination)
                    && EnemyRoomVolume.FindRoom(destination) == point.EntryRoom;
            }
            for(int attempt=0; attempt<6; attempt++)
            {
                Vector2 random=Random.insideUnitCircle*point.arrivalRadius;
                Vector3 candidate=point.transform.position+(point.IsVent ? Vector3.zero : new Vector3(random.x,0,random.y));
                if(Reachable(candidate,out destination) && EnemyRoomVolume.FindRoom(destination)==point.EntryRoom) return true;
            }
            return Reachable(point.transform.position,out destination) && EnemyRoomVolume.FindRoom(destination)==point.EntryRoom;
        }
        private void ChooseNext()
        {
            options.Clear(); destinations.Clear(); weights.Clear();
            foreach(var edge in CurrentPoint.connections)
            {
                if(edge.destination==null || edge.weight<=0) continue;
                float weight=PatrolWeights.Evaluate(edge.weight,edge.direction,ventWeight,EffectiveAILevel);
                if(weight<=0 || !DestinationFor(edge.destination,out var destination)) continue;
                options.Add(edge.destination); destinations.Add(destination); weights.Add(weight);
            }
            if(options.Count==0) { waitUntil=Time.time+Mathf.Max(.1f,retrySeconds); return; }
            int chosen=PatrolWeights.Choose(weights,Random.value);
            if(chosen<0) { waitUntil=Time.time+Mathf.Max(.1f,retrySeconds); return; }
            TargetPoint=options[chosen]; action=EnemyAction.Patrol;
            if(!Navigate(destinations[chosen])) Recover();
        }
        private void Recover()
        {
            target=null; Stop(); recovering=false;
            EnemyPatrolPoint nearest=null; Vector3 destination=default; float best=float.PositiveInfinity;
            var roomPoint=RoomPoint(currentRoom);
            if(roomPoint!=null && Reachable(roomPoint.transform.position,out destination)) nearest=roomPoint;
            else foreach(var point in points)
            {
                if(point==null || point.IsVent || !Reachable(point.transform.position,out var sampled)) continue;
                float length=0; var corners=path.corners;
                for(int i=1;i<corners.Length;i++) length+=Vector3.Distance(corners[i-1],corners[i]);
                if(length<best) { best=length; nearest=point; destination=sampled; }
            }
            if(nearest!=null && Navigate(destination)) { TargetPoint=nearest; action=EnemyAction.ReturnToPoint; }
            else { action=EnemyAction.Waiting; recovering=true; waitUntil=Time.time+Mathf.Max(.1f,retrySeconds); }
        }
        private void BeginVent()
        {
            if(!CurrentPoint.AllowsTraversal(gameObject) || CurrentPoint.ventRoute==null ||
                (!CurrentPoint.UsesPortals && CurrentPoint.ventRoute.Length==0))
            { waitUntil=Time.time+Mathf.Max(.1f,retrySeconds); return; }
            foreach(var step in CurrentPoint.ventRoute) if(step==null) { waitUntil=Time.time+retrySeconds; return; }
            if(CurrentPoint.UsesPortals && !PortalDwellComplete(CurrentPoint.entrancePortal,ref ventEntryAnchor,ref ventEntryStillSince)) return;
            Vector3 exitPosition = CurrentPoint.UsesPortals ? CurrentPoint.exitPortal.destination.position :
                CurrentPoint.ventRoute[CurrentPoint.ventRoute.Length-1].position;
            if(!NavMesh.SamplePosition(exitPosition,out var exitHit,1,agent.areaMask) ||
                EnemyRoomVolume.FindRoom(exitHit.position)!=CurrentPoint.ExitRoom)
            {
                // Do not commit to a pipe whose authored exit cannot rejoin navigation.
                waitUntil=Time.time+Mathf.Max(.1f,retrySeconds); return;
            }
            ventEntry=CurrentPoint; ventIndex=0; ventExitStillSince=-1; target=null; Stop(); agent.enabled=false;
            action=EnemyAction.Vent; currentRoom=0;
            if (ventEntry.UsesPortals)
            {
                Transform start = ventEntry.entrancePortal.destination;
                transform.SetPositionAndRotation(start.position, Quaternion.Euler(0,start.eulerAngles.y,0));
                if (NetworkView != null) NetworkView.Teleport();
                ventEntry.entrancePortal.PlayTransitionAudio(enemy: NetworkView);
            }
        }
        internal void ApplyNetworkPresentation(EnemyAction state, int room, int currentId, int targetId, string id, int level)
        {
            action = state; currentRoom = room; customActionId = id;
            baseAILevel = aiLevel = level;
            CurrentPoint = TargetPoint = null;
            if (points == null) return;
            foreach (var point in points)
            {
                if (point == null) continue;
                if (point.id == currentId) CurrentPoint = point;
                if (point.id == targetId) TargetPoint = point;
            }
        }
        private bool PortalDwellComplete(VentTeleportPoint portal,ref Vector3 anchor,ref float since)
        {
            if(portal==null || !portal.Allows(gameObject)) { anchor=transform.position; since=Time.time; return false; }
            float tolerance=Mathf.Max(0,portal.stationaryPositionTolerance);
            if(since<0 || (transform.position-anchor).sqrMagnitude>tolerance*tolerance)
            { anchor=transform.position; since=Time.time; }
            return Time.time-since>=Mathf.Max(0,portal.stationarySeconds);
        }
        private void UpdateVent()
        {
            bool atExitPortal = ventEntry.exitPortal != null && ventIndex == ventEntry.ventRoute.Length;
            Vector3 end = atExitPortal ? ventEntry.exitPortal.AIStandingPosition : ventEntry.ventRoute[ventIndex].position;
            Vector3 delta=end-transform.position;
            Vector3 next=Vector3.MoveTowards(transform.position,end,Mathf.Max(.01f,ventSpeed)*speedMultiplier*Time.deltaTime);
            if(global::VentSnare.InterceptVentMovement(this,transform.position,next)) return;
            transform.position=next;
            Vector3 horizontal=new Vector3(delta.x,0,delta.z);
            if(horizontal.sqrMagnitude>.001f) transform.rotation=Quaternion.LookRotation(horizontal,Vector3.up);
            if(Vector3.Distance(transform.position,end)>.02f) { ventExitStillSince=-1; return; }
            if (!atExitPortal && (ventIndex + 1 < ventEntry.ventRoute.Length || ventEntry.UsesPortals))
            {
                ventIndex++;
                return;
            }
            if (atExitPortal && !PortalDwellComplete(ventEntry.exitPortal,ref ventExitAnchor,ref ventExitStillSince)) return;
            var exit=RoomPoint(ventEntry.ExitRoom);
            Vector3 position=atExitPortal ? ventEntry.exitPortal.destination.position : transform.position;
            if(exit==null || !NavMesh.SamplePosition(position,out var hit,1,agent.areaMask) || EnemyRoomVolume.FindRoom(hit.position)!=exit.id)
                return;
            // Enable the agent on walkable ground, even when the corridor has no NavMesh.
            transform.position = hit.position;
            agent.enabled=true;
            if(!agent.Warp(hit.position)) { agent.enabled=false; transform.position=end; return; }
            currentRoom=exit.id;
            // Avoid retaining the vertical pipe orientation after rejoining navigation.
            transform.rotation=Quaternion.Euler(0,atExitPortal ? ventEntry.exitPortal.destination.eulerAngles.y : transform.eulerAngles.y,0);
            if (NetworkView != null) NetworkView.Teleport();
            if (atExitPortal) ventEntry.exitPortal.PlayTransitionAudio(enemy: NetworkView);
            TargetPoint=exit; action=EnemyAction.Patrol; nextVision=0;
            if(!Navigate(exit.transform.position)) Recover();
        }
    }
}
