using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MissionMoon.Editor
{
    public static class ShipCrashModelBuilder
    {
        const string Folder = "Assets/MissionMoon/Models/CrashVariants";

        [MenuItem("Mission Moon/Update ship crash variants")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode before updating the ship.");
            var d = UnityEngine.Object.FindFirstObjectByType<MoonCrashDirector>();
            if (!d || !d.visual) throw new InvalidOperationException("Open MoonCrash_Intro first.");
            var scene = d.gameObject.scene;
            EditorSceneManager.SaveScene(scene);
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            var existing = d.visual.GetComponent<ShipCrashStates>();
            if (existing) throw new InvalidOperationException("Variants are already installed. Use the existing rig.");

            // Preserve the FBX and GUID. The rig records overrides on the existing scene instance.
            d.hatchClip.SampleAnimation(d.visual.gameObject, 104f / 25f);
            var state = Undo.AddComponent<ShipCrashStates>(d.visual.gameObject);
            var parts = new List<ShipCrashStates.Part>();
            var renderers = d.visual.GetComponentsInChildren<MeshRenderer>(true);
            var scorched = Material("Scorched graphite", new Color(.065f,.072f,.075f));
            var metal = Material("Exposed titanium", new Color(.30f,.34f,.36f), .65f);
            var amber = Material("Damaged orange coating", new Color(.45f,.12f,.025f));

            foreach (var r in renderers)
            {
                var t = r.transform;
                string n = t.name;
                bool gear = n.StartsWith("Landing ") || n.StartsWith("Foot ") || n.StartsWith("Ankle ");
                bool engine = n.StartsWith("Engine ");
                bool antenna = n.StartsWith("Antenna ") && n != "Antenna mount";
                bool panel = n == "Hull inset equipment housing.001" || n == "Vent slot.002" || n == "Vent slot.003";
                bool tank = n.StartsWith("Tank ") && t.localPosition.z < -2.2f;
                if (!gear && !engine && !antenna && !panel && !tank && n != "Orange roof safety band.001") continue;
                var p = new ShipCrashStates.Part {
                    target=t, position=t.localPosition, rotation=t.localRotation, scale=t.localScale,
                    landingGear=gear, filter=t.GetComponent<MeshFilter>(), renderer=r, intactMaterials=r.sharedMaterials
                };
                p.intactMesh=p.filter.sharedMesh;
                if (gear)
                {
                    p.pivot=new Vector3(t.localPosition.x < 0 ? -2.60f : 2.65f, 1.85f, t.localPosition.z < 0 ? -1.85f : 1.85f);
                    p.brokenGear=t.localPosition.z < 0;
                    if (p.brokenGear && !n.StartsWith("Landing pivot"))
                    {
                        p.damagedMesh=DamagedMesh(p.filter, .18f, n);
                        if(n.StartsWith("Landing ivory")) p.damagedMaterials=new[]{amber};
                    }
                }
                if(engine)
                {
                    p.damageAngles=new Vector3(0,0,-13);
                    p.damageOffset=new Vector3(.12f,-.12f,0);
                    if(n=="Engine bell" || n=="Engine orange rim")
                        p.damagedMesh=DamagedMesh(p.filter,.30f,n);
                    p.damagedMaterials=Enumerable.Repeat(scorched,r.sharedMaterials.Length).ToArray();
                }
                if(antenna)
                {
                    var hinge=new Vector3(2.20f,4.77f,0);
                    var bend=Quaternion.Euler(-32,0,-27);
                    p.damageOffset=hinge+bend*(p.position-hinge)-p.position;
                    p.damageAngles=new Vector3(-32,0,-27);
                }
                if(panel)
                {
                    p.damageOffset=new Vector3(.08f,-.12f,-.40f);
                    p.damageAngles=new Vector3(24,-12,20);
                    p.damagedMesh=DamagedMesh(p.filter,.20f,n);
                    p.damagedMaterials=Enumerable.Repeat(amber,r.sharedMaterials.Length).ToArray();
                }
                if(tank)
                {
                    p.damagedMesh=DamagedMesh(p.filter,.16f,n);
                    p.damageAngles=new Vector3(-5,0,4);
                    p.damageOffset=new Vector3(.07f,-.07f,-.05f);
                }
                if(n=="Orange roof safety band.001") p.damagedMesh=DamagedMesh(p.filter,.13f,n);
                parts.Add(p);
            }
            state.parts=parts.ToArray();
            var equipment=new GameObject("Damage - exposed service equipment");
            equipment.transform.SetParent(d.visual,false);
            state.exposedEquipment=equipment;
            Box("Recessed service backing",equipment.transform,new Vector3(2.85f,3.44f,-2.075f),new Vector3(.70f,.74f,.055f),scorched);
            for(int i=0;i<5;i++) Box("Cooling fin "+i,equipment.transform,new Vector3(2.85f,3.18f+i*.115f,-2.14f),new Vector3(.53f,.035f,.10f),metal);
            for(int i=0;i<3;i++)
            {
                var cable=Box("Severed service lead "+i,equipment.transform,new Vector3(2.67f+i*.13f,2.91f,-2.21f),new Vector3(.035f,.38f,.035f),i==1?amber:scorched);
                cable.transform.localRotation=Quaternion.Euler(-15-i*12,0,-14+i*14);
            }
            // A separate piece of torn thermal armour becomes a recoverable repair prop.
            var source=renderers.First(r=>r.name=="Hull inset equipment housing.001");
            var fragment=UnityEngine.Object.Instantiate(source.gameObject,d.visual);
            fragment.name="Debris - torn engine service panel";
            fragment.GetComponent<MeshFilter>().sharedMesh=DamagedMesh(fragment.GetComponent<MeshFilter>(),.24f,"Detached service panel");
            state.debris=fragment.transform;
            if(fragment.TryGetComponent<MeshCollider>(out var fragmentCollider)) fragmentCollider.sharedMesh=fragment.GetComponent<MeshFilter>().sharedMesh;
            state.debrisAttachedPosition=source.transform.localPosition;
            state.debrisAttachedRotation=source.transform.localRotation;
            state.debrisLandedPosition=new Vector3(3.9f,.27f,-4.1f);
            state.debrisLandedRotation=Quaternion.Euler(0,18,6);
            var marker=new GameObject("RepairPoint - engine service assembly");marker.transform.SetParent(equipment.transform,false);marker.transform.localPosition=new Vector3(2.85f,3.44f,-2.35f);
            var gearMarker=new GameObject("RepairPoint - rear landing strut");gearMarker.transform.SetParent(equipment.transform,false);gearMarker.transform.localPosition=new Vector3(2.65f,1.1f,-2.15f);
            d.crashStates=state;
            AddImpactScars(d);
            AddFlightFins(d);
            SaveVariant(d,state,"LunarHabitat_Flight",0,0);
            SaveVariant(d,state,"LunarHabitat_Landing",1,0);
            SaveVariant(d,state,"LunarHabitat_Crashed",1,1);
            state.Apply(1,1);
            d.FitLandingToGround();
            d.engineLight.intensity=0;
            d.view.transform.position=d.ship.position+new Vector3(10,5.2f,-10);
            d.view.transform.LookAt(d.ship.position+Vector3.up*2.5f);d.view.fieldOfView=46;
            EditorUtility.SetDirty(d);EditorUtility.SetDirty(state);
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            Debug.Log("[Mission Moon] Flight / Landing / Crashed prefabs created; crash rig installed in existing scene.");
        }

        public static void AddImpactScars(MoonCrashDirector d)
        {
            var state=d.crashStates;
            if(state.exposedEquipment.transform.Find("Impact abrasion")) return;
            var hull=d.visual.GetComponentsInChildren<MeshCollider>(true).First(x=>x.name=="HULL | repaired continuous pressure shell");
            var root=new GameObject("Impact abrasion");root.transform.SetParent(state.exposedEquipment.transform,false);
            var dark=Material("Impact abrasion graphite",new Color(.075f,.065f,.055f));
            var silver=Material("Scraped bare alloy",new Color(.43f,.45f,.44f),.55f);
            for(int stripe=0;stripe<9;stripe++)
            {
                var vertices=new List<Vector3>();var triangles=new List<int>();
                float x0=-2.10f+stripe*.07f;
                float y0=2.30f+stripe*.075f;
                float length=.75f+(stripe%3)*.24f;
                float width=stripe%3==0?.065f:.025f;
                for(int j=0;j<9;j++)
                {
                    float u=j/8f;
                    float x=x0+u*length;
                    float y=y0+u*.30f+Mathf.Sin(j*1.8f+stripe)*.018f;
                    float half=width*Mathf.Sin(u*Mathf.PI)+.001f;
                    for(int side=0;side<2;side++)
                    {
                        var origin=d.visual.TransformPoint(new Vector3(x,y+(side==0?-half:half),-6));
                        var ray=new Ray(origin,d.visual.TransformDirection(Vector3.forward));
                        if(!hull.Raycast(ray,out var hit,10)) throw new InvalidOperationException("Abrasion projection missed hull.");
                        vertices.Add(d.visual.InverseTransformPoint(hit.point)-Vector3.forward*.012f);
                    }
                    if(j>0){int k=j*2;triangles.AddRange(new[]{k-2,k-1,k,k-1,k+1,k});}
                }
                var mesh=new Mesh{name="Hull scrape "+stripe};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
                string path=Folder+"/HullScrape_"+stripe+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(old){EditorUtility.CopySerialized(mesh,old);UnityEngine.Object.DestroyImmediate(mesh);mesh=old;}else AssetDatabase.CreateAsset(mesh,path);
                var go=new GameObject("Scraped pressure hull "+stripe,typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(root.transform,false);go.GetComponent<MeshFilter>().sharedMesh=mesh;go.GetComponent<MeshRenderer>().sharedMaterial=stripe%3==1?silver:dark;
            }
            EditorUtility.SetDirty(state);
        }

        public static void RefreshVariants()
        {
            var d=UnityEngine.Object.FindFirstObjectByType<MoonCrashDirector>();
            SaveVariant(d,d.crashStates,"LunarHabitat_Flight",0,0);
            SaveVariant(d,d.crashStates,"LunarHabitat_Landing",1,0);
            SaveVariant(d,d.crashStates,"LunarHabitat_Crashed",1,1);
            d.crashStates.Apply(1,1);AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(d.gameObject.scene);
        }

        public static void ConfigurePortGearDamage(MoonCrashDirector d)
        {
            var amber=Material("Damaged orange coating",new Color(.45f,.12f,.025f));
            foreach(var p in d.crashStates.parts.Where(p=>p.landingGear))
            {
                // Facing forward from the cockpit (-model X), port is -model Z.
                p.brokenGear=p.pivot.z<0;
                if(p.brokenGear && !p.target.name.StartsWith("Landing pivot"))
                {
                    if(!p.damagedMesh) p.damagedMesh=DamagedMesh(p.filter,.18f,p.target.name);
                    if(p.target.name.StartsWith("Landing ivory")) p.damagedMaterials=new[]{amber};
                }
            }
            EditorUtility.SetDirty(d.crashStates);
        }

        public static void AddFlightFins(MoonCrashDirector d)
        {
            if(d.visual.Find("Flight fin - port")) return;
            var ivory=Material("Fin ivory",new Color(.95f,.90f,.77f));
            var orange=Material("Fin orange tips",new Color(1,.20f,.025f));
            var teal=Material("Fin teal underside",new Color(.035f,.19f,.23f),.25f);
            var additions=d.crashStates.parts.ToList();
            for(int side=-1;side<=1;side+=2)
            {
                var pivot=new Vector3(2.7f,2.82f,side*1.45f);
                var outline=new[]{new Vector3(2.42f,2.87f,side*1.4f),new Vector3(2.95f,2.99f,side*3.30f),new Vector3(3.55f,2.99f,side*3.23f),new Vector3(3.65f,2.85f,side*1.25f)};
                var vertices=new Vector3[8];
                for(int i=0;i<4;i++){vertices[i]=outline[i]-pivot+Vector3.up*.06f;vertices[i+4]=outline[i]-pivot-Vector3.up*.06f;}
                int[] top={0,1,2,0,2,3};int[] bottom={4,6,5,4,7,6};
                int[] edge={0,4,5,0,5,1,2,6,7,2,7,3,3,7,4,3,4,0};
                int[] tip={1,5,6,1,6,2};
                // Reverse mirrored winding so both top surfaces face outwards.
                if(side<0){Array.Reverse(top);Array.Reverse(bottom);Array.Reverse(edge);Array.Reverse(tip);}
                var mesh=new Mesh{name="Swept manoeuvring fin "+side};mesh.vertices=vertices;mesh.subMeshCount=3;
                mesh.SetTriangles(top,0);mesh.SetTriangles(bottom.Concat(edge).ToArray(),1);mesh.SetTriangles(tip,2);mesh.RecalculateNormals();mesh.RecalculateBounds();
                string path=Folder+"/FlightFin_"+(side<0?"Port":"Starboard")+".asset";
                var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(old){EditorUtility.CopySerialized(mesh,old);UnityEngine.Object.DestroyImmediate(mesh);mesh=old;}else AssetDatabase.CreateAsset(mesh,path);
                var g=new GameObject(side<0?"Flight fin - port":"Flight fin - starboard",typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider));
                g.transform.SetParent(d.visual,false);g.transform.localPosition=pivot;g.GetComponent<MeshFilter>().sharedMesh=mesh;g.GetComponent<MeshRenderer>().sharedMaterials=new[]{ivory,teal,orange};g.GetComponent<MeshCollider>().sharedMesh=mesh;
                var p=new ShipCrashStates.Part{target=g.transform,position=pivot,rotation=Quaternion.identity,scale=Vector3.one,filter=g.GetComponent<MeshFilter>(),intactMesh=mesh,renderer=g.GetComponent<Renderer>(),intactMaterials=g.GetComponent<Renderer>().sharedMaterials};
                if(side<0){p.damageAngles=new Vector3(-13,0,8);p.damagedMesh=DamagedMesh(p.filter,.18f,"Port flight fin");}
                additions.Add(p);
                var nozzle=GameObject.CreatePrimitive(PrimitiveType.Cylinder);nozzle.name="Fin manoeuvring nozzle";nozzle.transform.SetParent(g.transform,false);
                nozzle.transform.localPosition=new Vector3(.49f,-.12f,side*1.37f);nozzle.transform.localScale=new Vector3(.19f,.12f,.19f);nozzle.GetComponent<Renderer>().sharedMaterial=teal;
            }
            d.crashStates.parts=additions.ToArray();EditorUtility.SetDirty(d.crashStates);
        }

        static void SaveVariant(MoonCrashDirector d,ShipCrashStates state,string name,float gear,float damage)
        {
            var clone=UnityEngine.Object.Instantiate(d.visual.gameObject);
            clone.name=name;clone.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            if(PrefabUtility.IsPartOfPrefabInstance(clone)) PrefabUtility.UnpackPrefabInstance(clone,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            var rig=clone.GetComponent<ShipCrashStates>();rig.Apply(gear,damage);
            // These are self-contained model prefabs, without scene lights or particles.
            foreach(var light in clone.GetComponentsInChildren<Light>(true)) UnityEngine.Object.DestroyImmediate(light.gameObject);
            foreach(var ps in clone.GetComponentsInChildren<ParticleSystem>(true)) UnityEngine.Object.DestroyImmediate(ps.gameObject);
            PrefabUtility.SaveAsPrefabAsset(clone,Folder+"/"+name+".prefab");
            UnityEngine.Object.DestroyImmediate(clone);
        }

        static Mesh DamagedMesh(MeshFilter filter,float strength,string name)
        {
            var mesh=UnityEngine.Object.Instantiate(filter.sharedMesh);
            mesh.name=name+" - impact deformation";
            var bounds=mesh.bounds;var vertices=mesh.vertices;
            for(int i=0;i<vertices.Length;i++)
            {
                var v=vertices[i];var q=v-bounds.center;
                float nx=q.x/Mathf.Max(bounds.extents.x,.001f);
                float ny=q.y/Mathf.Max(bounds.extents.y,.001f);
                float nz=q.z/Mathf.Max(bounds.extents.z,.001f);
                float dent=Mathf.Exp(-((nx-.55f)*(nx-.55f)*3+(ny+.15f)*(ny+.15f)*2));
                q.x*=1-strength*dent;
                q.y+=bounds.extents.y*strength*dent*(.6f+.4f*Mathf.Sin(nz*8));
                q.z+=bounds.extents.z*strength*dent*Mathf.Sin(nx*5+ny*4);
                vertices[i]=bounds.center+q;
            }
            mesh.vertices=vertices;mesh.RecalculateNormals();mesh.RecalculateBounds();
            string safe=string.Concat(name.Select(c=>char.IsLetterOrDigit(c)?c:'_'));
            string path=Folder+"/"+safe+"_Damaged.asset";
            var previous=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(previous){EditorUtility.CopySerialized(mesh,previous);UnityEngine.Object.DestroyImmediate(mesh);return previous;}
            AssetDatabase.CreateAsset(mesh,path);return mesh;
        }
        static Material Material(string name,Color color,float metallic=0)
        {
            string path=Folder+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!m){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}
            m.SetColor("_BaseColor",color);m.SetFloat("_Metallic",metallic);m.SetFloat("_Smoothness",.23f);return m;
        }
        static GameObject Box(string name,Transform parent,Vector3 position,Vector3 size,Material material)
        {
            var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;g.transform.SetParent(parent,false);g.transform.localPosition=position;g.transform.localScale=size;g.GetComponent<Renderer>().sharedMaterial=material;return g;
        }
    }
}
