using System.Collections.Generic;
using UnityEngine;

namespace Asylum.Enemies
{
    public enum PlayerTransport { Wheelchair, ElectricScooter }

    // AI perception signal, independent of AudioSource volume and wall occlusion.
    public class PlayerMovementNoise : MonoBehaviour
    {
        public static readonly List<PlayerMovementNoise> Active=new List<PlayerMovementNoise>();
        public PlayerTransport transport;
        [Min(0)] public float wheelchairRadius=1;
        [Min(0)] public float scooterRadius=5;
        [Min(0)] public float minimumMoveSpeed=.05f;
        [Min(0)] public float minimumTurnSpeed=5;
        [Min(0)] public float signalHoldSeconds=.15f;
        [Min(.1f)] public float teleportCutoff=2;
        public EnemyTarget owner;
        private Vector3 previousPosition;
        private Quaternion previousRotation;
        private float audibleUntil=float.NegativeInfinity;
        public float Radius => Mathf.Max(0,transport==PlayerTransport.Wheelchair ? wheelchairRadius : scooterRadius);
        public bool IsAudible => isActiveAndEnabled && (owner==null || owner.alive) && Time.time<=audibleUntil;
        public Vector3 Position
        {
            get
            {
                if(owner!=null) return owner.NavigationPosition;
                var controller=GetComponent<CharacterController>();
                return controller!=null ? transform.TransformPoint(controller.center-Vector3.up*controller.height*.5f) : transform.position;
            }
        }
        private void OnEnable()
        {
            if(!Active.Contains(this)) Active.Add(this);
            if(owner==null) owner=GetComponent<EnemyTarget>();
            ResetTracking();
        }
        private void OnDisable() { Active.Remove(this); audibleUntil=float.NegativeInfinity; }
        public void ResetTracking()
        { previousPosition=transform.position; previousRotation=transform.rotation; audibleUntil=float.NegativeInfinity; }
        private void LateUpdate()
        {
            Vector3 movement=transform.position-previousPosition; movement.y=0;
            float turn=Quaternion.Angle(previousRotation,transform.rotation);
            previousPosition=transform.position; previousRotation=transform.rotation;
            if(Time.deltaTime<=0 || movement.magnitude>teleportCutoff || turn>90)
            { audibleUntil=float.NegativeInfinity; return; }
            if(movement.magnitude/Time.deltaTime>minimumMoveSpeed || turn/Time.deltaTime>minimumTurnSpeed)
                audibleUntil=Time.time+Mathf.Max(0,signalHoldSeconds);
        }
        public static PlayerMovementNoise NearestAudible(Vector3 listener)
        {
            PlayerMovementNoise nearest=null; float best=float.PositiveInfinity;
            foreach(var source in Active)
            {
                if(source==null || !source.IsAudible || source.Radius<=0) continue;
                float distance=(source.Position-listener).sqrMagnitude;
                if(distance<=source.Radius*source.Radius && distance<best) { best=distance; nearest=source; }
            }
            return nearest;
        }
    }
}
