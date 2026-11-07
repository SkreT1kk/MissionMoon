using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MissionMoon
{
    public sealed class CaveRubbleBarrier : MonoBehaviour
    {
        public CaveRubbleRock[] rocks = System.Array.Empty<CaveRubbleRock>();
        public Material dustMaterial;
        public MoonCrashDirector director;
        public int DebrisCount => debris.Count;
        public int BrokenCount
        {
            get { int count=0; foreach(var rock in rocks) if(rock.Broken)count++; return count; }
        }
        sealed class Chip { public Rigidbody body; public Vector3 scale; public float born; }
        readonly List<Chip> debris = new List<Chip>();
        ParticleSystem dust;

        void Awake()
        {
            var emitter = new GameObject("Drill • stone dust");
            emitter.transform.SetParent(transform, false);
            dust = emitter.AddComponent<ParticleSystem>();
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=dust.main; main.loop=true; main.playOnAwake=false;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.startLifetime=new ParticleSystem.MinMaxCurve(.25f,.75f);
            main.startSize=new ParticleSystem.MinMaxCurve(.035f,.12f);
            main.maxParticles=240; main.gravityModifier=.025f;
            var emission=dust.emission; emission.enabled=false;
            var shape=dust.shape; shape.enabled=false;
            var fade=dust.colorOverLifetime; fade.enabled=true;
            var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(.6f,0),new GradientAlphaKey(0,1)});
            fade.color=gradient;
            var renderer=dust.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial=dustMaterial;renderer.shadowCastingMode=ShadowCastingMode.Off;
            dust.Play();
        }

        internal void EmitCut(CaveRubbleRock rock, Vector3 point, Vector3 normal, bool broken)
        {
            Color color=rock.GetComponent<MeshRenderer>().sharedMaterial.GetColor("_BaseColor");
            if(dust)
                for(int i=0;i<(broken?36:12);i++)
                {
                    var p=new ParticleSystem.EmitParams();
                    p.position=point+normal*.06f+Random.insideUnitSphere*.045f;
                    p.velocity=normal*Random.Range(.25f,.8f)+Random.insideUnitSphere*.45f+Vector3.up*.15f;
                    p.startColor=Color.Lerp(color,new Color(.65f,.59f,.55f),.4f);
                    dust.Emit(p,1);
                }
            int pieces=broken?7:2;
            for(int i=0;i<pieces;i++)
            {
                if(debris.Count>=72) RemoveChip(0);
                var go=new GameObject("Drill • loose rock chip");
                go.layer=2; // Ignore Raycast: moving chips must not intercept the next drill cut.
                go.transform.SetParent(transform,true);
                go.transform.position=point+normal*.14f+Random.insideUnitSphere*.16f;
                go.transform.rotation=Random.rotation;
                float size=broken?Random.Range(.11f,.22f):Random.Range(.045f,.09f);
                go.transform.localScale=Vector3.one*size;
                go.AddComponent<MeshFilter>().sharedMesh=rock.GetComponent<MeshFilter>().sharedMesh;
                go.AddComponent<MeshRenderer>().sharedMaterial=rock.GetComponent<MeshRenderer>().sharedMaterial;
                var collider=go.AddComponent<SphereCollider>();collider.radius=.85f;
                if(director)Physics.IgnoreCollision(collider,director.player,true);
                var body=go.AddComponent<Rigidbody>();body.useGravity=false;body.mass=.08f;
                body.maxDepenetrationVelocity=1;body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
                body.linearVelocity=normal*Random.Range(.5f,1.1f)+Random.insideUnitSphere*.55f+Vector3.up*.25f;
                body.angularVelocity=Random.insideUnitSphere*4;
                debris.Add(new Chip{body=body,scale=go.transform.localScale,born=Time.time});
            }
        }

        void FixedUpdate()
        {
            foreach(var chip in debris)
                if(chip.body&&!chip.body.isKinematic)
                {
                    chip.body.AddForce(Vector3.down*1.62f,ForceMode.Acceleration);
                    chip.body.linearVelocity=Vector3.ClampMagnitude(chip.body.linearVelocity,2.4f);
                }
        }
        void Update()
        {
            for(int i=debris.Count-1;i>=0;i--)
            {
                var chip=debris[i];float age=Time.time-chip.born;
                if(!chip.body||age>6){RemoveChip(i);continue;}
                if(age>4.5f)chip.body.transform.localScale=chip.scale*Mathf.Clamp01((6-age)/1.5f);
                if(age>2){var collider=chip.body.GetComponent<Collider>();if(collider)collider.enabled=false;}
            }
        }
        void RemoveChip(int index)
        {
            var chip=debris[index];
            if(chip.body){chip.body.gameObject.SetActive(false);Destroy(chip.body.gameObject);}
            debris.RemoveAt(index);
        }
        public void ResetState()
        {
            for(int i=debris.Count-1;i>=0;i--)RemoveChip(i);
            foreach(var rock in rocks)if(rock)rock.ResetRock();
            if(dust){dust.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);dust.Play();}
        }
        void OnDisable()
        {
            for(int i=debris.Count-1;i>=0;i--)RemoveChip(i);
            if(dust)dust.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
