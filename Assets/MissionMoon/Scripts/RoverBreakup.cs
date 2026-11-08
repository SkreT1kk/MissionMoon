using System;
using System.Collections.Generic;
using UnityEngine;

namespace MissionMoon
{
    public sealed class RoverBreakup : MonoBehaviour
    {
        [Serializable] public sealed class Piece
        {
            public Transform anchor;
            public Mesh mesh;
            public Material[] materials;
            public Vector3 localCenter;
        }
        public Piece[] pieces = Array.Empty<Piece>();
        sealed class FlyingPiece
        {
            public Rigidbody body;
            public Collider collider;
            public Vector3 scale;
            public float born, lifetime, gravity;
        }
        readonly List<FlyingPiece> flying = new List<FlyingPiece>();
        Renderer[] intactRenderers;
        Collider[] intactColliders;
        Light[] intactLights;
        bool[] rendererStates, colliderStates, lightStates;
        GameObject debrisRoot;
        public bool Exploded { get; private set; }
        public int ActivePieces => flying.Count;

        void Awake() => CaptureIntact();
        void CaptureIntact()
        {
            if(intactRenderers!=null)return;
            intactRenderers=GetComponentsInChildren<Renderer>(true);
            intactColliders=GetComponentsInChildren<Collider>(true);
            intactLights=GetComponentsInChildren<Light>(true);
            rendererStates=new bool[intactRenderers.Length];colliderStates=new bool[intactColliders.Length];lightStates=new bool[intactLights.Length];
            for(int i=0;i<rendererStates.Length;i++)rendererStates[i]=intactRenderers[i].enabled;
            for(int i=0;i<colliderStates.Length;i++)colliderStates[i]=intactColliders[i].enabled;
            for(int i=0;i<lightStates.Length;i++)lightStates[i]=intactLights[i].enabled;
        }

        public void Explode(CharacterController player, Vector3 inheritedVelocity)
        {
            if(Exploded)return;
            CaptureIntact();Exploded=true;
            debrisRoot=new GameObject("Rover • flying wreckage");
            Vector3 origin=transform.position+Vector3.up*.65f;
            for(int i=0;i<pieces.Length;i++)
            {
                var part=pieces[i];if(!part.anchor||!part.mesh)continue;
                var go=new GameObject("Rover fragment "+i);go.layer=2;
                go.transform.SetParent(debrisRoot.transform,false);
                go.transform.SetPositionAndRotation(part.anchor.TransformPoint(part.localCenter),part.anchor.rotation);
                go.transform.localScale=part.anchor.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh=part.mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials=part.materials;
                var collider=go.AddComponent<BoxCollider>();
                collider.center=part.mesh.bounds.center;
                var size=part.mesh.bounds.size;
                collider.size=new Vector3(Mathf.Max(.03f,size.x),Mathf.Max(.03f,size.y),Mathf.Max(.03f,size.z));
                if(player)Physics.IgnoreCollision(collider,player,true);
                var body=go.AddComponent<Rigidbody>();body.useGravity=false;
                body.mass=Mathf.Clamp(collider.bounds.size.magnitude*.08f,.025f,.35f);
                body.maxDepenetrationVelocity=1.5f;body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
                body.linearDamping=.04f;body.angularDamping=.08f;
                var outward=go.transform.position-origin;outward.y=Mathf.Max(.15f,outward.y*.3f);
                outward=(outward.normalized+UnityEngine.Random.insideUnitSphere*.25f).normalized;
                bool drifting=i%4==0;
                body.linearVelocity=outward*UnityEngine.Random.Range(2.2f,4.5f)+Vector3.up*UnityEngine.Random.Range(1.0f,2.7f)+Vector3.ClampMagnitude(inheritedVelocity,5)*.3f;
                body.angularVelocity=UnityEngine.Random.insideUnitSphere*UnityEngine.Random.Range(2.5f,7f);
                flying.Add(new FlyingPiece{body=body,collider=collider,scale=go.transform.localScale,born=Time.time,
                    lifetime=drifting?UnityEngine.Random.Range(9f,13f):UnityEngine.Random.Range(4.5f,8f),gravity=drifting?.35f:1.62f});
            }
            foreach(var renderer in intactRenderers)if(renderer)renderer.enabled=false;
            foreach(var collider in intactColliders)if(collider)collider.enabled=false;
            foreach(var light in intactLights)if(light)light.enabled=false;
        }
        void FixedUpdate()
        {
            foreach(var part in flying)
                if(part.body&&!part.body.isKinematic)
                {
                    part.body.AddForce(Vector3.down*part.gravity,ForceMode.Acceleration);
                    part.body.linearVelocity=Vector3.ClampMagnitude(part.body.linearVelocity,6);
                }
        }
        void Update()
        {
            for(int i=flying.Count-1;i>=0;i--)
            {
                var part=flying[i];float age=Time.time-part.born;
                if(!part.body||age>=part.lifetime){Remove(i);continue;}
                if(age>part.lifetime-1.4f)part.body.transform.localScale=part.scale*Mathf.Clamp01((part.lifetime-age)/1.4f);
                if(age>3.5f&&part.collider)part.collider.enabled=false;
            }
            if(flying.Count==0&&debrisRoot){Destroy(debrisRoot);debrisRoot=null;}
        }
        void Remove(int index)
        {
            var part=flying[index];if(part.body){part.body.gameObject.SetActive(false);Destroy(part.body.gameObject);}flying.RemoveAt(index);
        }
        public void ResetExplosion()
        {
            for(int i=flying.Count-1;i>=0;i--)Remove(i);
            if(debrisRoot){Destroy(debrisRoot);debrisRoot=null;}
            if(intactRenderers!=null)
            {
                for(int i=0;i<intactRenderers.Length;i++)if(intactRenderers[i])intactRenderers[i].enabled=rendererStates[i];
                for(int i=0;i<intactColliders.Length;i++)if(intactColliders[i])intactColliders[i].enabled=colliderStates[i];
                for(int i=0;i<intactLights.Length;i++)if(intactLights[i])intactLights[i].enabled=lightStates[i];
            }
            Exploded=false;
        }
        void OnDestroy()
        {
            if(debrisRoot)Destroy(debrisRoot);
        }
    }
}
