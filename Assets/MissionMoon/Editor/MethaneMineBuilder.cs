using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace MissionMoon.Editor
{
    public static class MethaneMineBuilder
    {
        const string Folder="Assets/MissionMoon/Generated/MethaneMine/";
        const int Sections=180;
        // Uneven descending passages alternate with chambers; these are floor positions.
        static readonly Vector3[] Knots={
            new Vector3(28,0,0),new Vector3(22,-1.4f,.3f),new Vector3(14,-5,-1),
            new Vector3(10,-8,-10),new Vector3(-2,-13,-17),new Vector3(-15,-18,-11),
            new Vector3(-22,-22,-4),new Vector3(-19,-26,5),new Vector3(-10,-32,4),
            new Vector3(0,-32,0),new Vector3(8,-32,-3)
        };
        static readonly float[] Widths={3.8f,3.3f,2.65f,5,3,5.4f,2.6f,3.9f,2.25f,3.4f,2.8f};
        static readonly float[] Heights={5,4.5f,4.8f,7.7f,4.5f,9,4.3f,6,4.9f,5.4f,3.6f};
        static readonly float[] Arc=BuildArc();
        static readonly Vector2[] Profile={
            new Vector2(-1,.12f),new Vector2(-.65f,.035f),new Vector2(-.23f,0),
            new Vector2(.23f,0),new Vector2(.65f,.06f),new Vector2(1,.14f),
            new Vector2(1.1f,.32f),new Vector2(.98f,.68f),new Vector2(.63f,.97f),
            new Vector2(.15f,1.08f),new Vector2(-.36f,1.02f),new Vector2(-.87f,.83f),
            new Vector2(-1.12f,.48f),new Vector2(-1.13f,.19f)
        };

        [MenuItem("Mission Moon/Build methane cave")]
        public static string Build()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Exit Play mode first.");
            var director=Object.FindAnyObjectByType<MoonCrashDirector>();
            var ground=GameObject.Find("Moon • crater field");
            if(!director||!ground)throw new InvalidOperationException("Open the MoonCrash scene.");
            System.IO.Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var previous=Object.FindAnyObjectByType<MethaneMine>();
            var source=previous&&previous.sourceTerrainMesh?previous.sourceTerrainMesh:ground.GetComponent<MeshFilter>().sharedMesh;
            var sampler=new GameObject("Cave terrain sampler"){hideFlags=HideFlags.HideAndDontSave};
            sampler.transform.SetPositionAndRotation(ground.transform.position,ground.transform.rotation);
            sampler.transform.localScale=ground.transform.lossyScale;
            var sampleCollider=sampler.AddComponent<MeshCollider>();sampleCollider.sharedMesh=source;
            Physics.SyncTransforms();
            float Original(float x,float z)
            {
                if(!sampleCollider.Raycast(new Ray(new Vector3(x,150,z),Vector3.down),out var h,350))
                    throw new InvalidOperationException($"No terrain at {x},{z}.");
                return h.point.y;
            }
            try
            {
                float entryY=Original(78,-55);
                if(previous)Undo.DestroyObjectImmediate(previous.gameObject);
                var root=new GameObject("Resources • methane cave");
                Undo.RegisterCreatedObjectUndo(root,"Replace mine with natural cave");
                root.transform.position=new Vector3(50,entryY,-55);
                var mine=root.AddComponent<MethaneMine>();mine.director=director;mine.sourceTerrainMesh=source;
                mine.depth=32;mine.safeRadius=40;mine.lakeRadius=2.2f;
                var stone=new[]{
                    Mat("Cave • violet shale",new Color(.36f,.28f,.33f)),
                    Mat("Cave • warm shale",new Color(.40f,.31f,.34f)),
                    Mat("Cave • blue basalt",new Color(.30f,.27f,.35f)),
                    Mat("Cave • rusty seams",new Color(.40f,.31f,.30f)),
                    Mat("Cave • mineral gray",new Color(.33f,.30f,.35f))
                };
                foreach(var mat in stone){mat.SetFloat("_Cull",0);mat.SetFloat("_Smoothness",.025f);mat.EnableKeyword("_EMISSION");mat.SetColor("_EmissionColor",mat.GetColor("_BaseColor")*.045f);EditorUtility.SetDirty(mat);}
                var amber=Mat("Entrance orange",new Color(1,.39f,.08f),true);
                var methane=Mat("Liquid methane",new Color(.10f,.55f,.61f),false,"MissionMoon/Mine Methane");
                methane.SetFloat("_LakeRadius",mine.lakeRadius);
                var oxygen=Mat("Oxygen membrane",new Color(.3f,.9f,1,.28f),false,"MissionMoon/Oxygen Pocket");
                var mineral=Mat("Cave • turquoise mineral",new Color(.11f,.62f,.62f),true);
                var rings=new Vector3[Sections+1][];var route=new Vector3[Sections+1];
                var cave=new Facets(stone.Length);
                for(int i=0;i<=Sections;i++)
                {
                    float t=i/(float)Sections;var p=Route(t);var right=Right(t);
                    float w=Width(t),h=Height(t);rings[i]=new Vector3[Profile.Length];
                    for(int j=0;j<Profile.Length;j++)
                    {
                        var q=Profile[j];float n=(Mathf.PerlinNoise(i*.38f+12,j*2.71f)-.5f)*2;
                        float y=q.y*h+(j<=5?0:n*.55f);
                        if (j <= 5 && t >= .53f && t <= .63f) y -= 12f;
                        rings[i][j]=p+right*(q.x*w+n*(j<=5?.06f:.25f))+Vector3.up*y;
                    }
                    route[i]=(rings[i][2]+rings[i][3])*.5f;
                    if(i==0)continue;
                    for(int j=0;j<Profile.Length;j++)
                    {
                        int next=(j+1)%Profile.Length;
                        cave.Quad(rings[i-1][j],rings[i][j],rings[i][next],rings[i-1][next]);
                    }
                }
                var back=Route(1)+Vector3.up*(Height(1)*.5f);
                for(int j=0;j<Profile.Length;j++)cave.Triangle(back,rings[Sections][(j+1)%Profile.Length],rings[Sections][j]);
                var shell=MeshObject("Cave • uneven floor walls and ceiling",root.transform,cave.Save("CaveInterior"),stone,true);
                mine.passageFloor=route;
                var chasm = new GameObject("Cave chasm • fatal fall");
                chasm.transform.SetParent(root.transform, false);
                chasm.transform.localPosition = Route(.58f) + Vector3.down * 6;
                chasm.transform.localRotation = Quaternion.LookRotation(Route(.63f) - Route(.53f), Vector3.up);
                var death = chasm.AddComponent<BoxCollider>();
                death.isTrigger = true;
                death.size = new Vector3(Width(.58f) * 2 + .5f, 5, Vector3.Distance(Route(.53f), Route(.63f)));
                chasm.AddComponent<CaveFallTrigger>();
                var shellCollider=shell.GetComponent<MeshCollider>();Physics.SyncTransforms();
                // Cut the surface only where the real entrance intersects it, keeping the buried ceiling.
                bool IsEntranceVoid(float x,float z)
                {
                    float original=Original(x,z);var top=new Vector3(x,original+.025f,z);
                    if(!shellCollider.Raycast(new Ray(top,Vector3.down),out var hit,30))return false;
                    if(hit.normal.y<.65f||hit.point.y>=original+.015f)return false;
                    var floor=hit.point+Vector3.up*.12f;
                    return !shellCollider.Raycast(new Ray(floor,Vector3.up),out var roof,original-floor.y+.035f);
                }
                var v=new List<Vector3>(source.vertices);var tr=new List<int>();
                var uv=new List<Vector2>(source.uv);while(uv.Count<v.Count)uv.Add(Vector2.zero);
                var colors=new List<Color>(source.colors);while(colors.Count<v.Count)colors.Add(Color.white);
                var src=source.triangles;
                for(int i=0;i<src.Length;i+=3)
                {
                    var p=ground.transform.TransformPoint((v[src[i]]+v[src[i+1]]+v[src[i+2]])/3);
                    if(p.x>55&&p.x<85&&p.z> -65&&p.z< -45)continue;
                    tr.Add(src[i]);tr.Add(src[i+1]);tr.Add(src[i+2]);
                }
                const int NX=120,NZ=80;int start=v.Count;
                for(int z=0;z<=NZ;z++)for(int x=0;x<=NX;x++)
                {
                    float wx=55+x*.25f,wz=-65+z*.25f;
                    v.Add(ground.transform.InverseTransformPoint(new Vector3(wx,Original(wx,wz),wz)));
                    uv.Add(new Vector2(wx,wz)*.05f);
                    int ix=Mathf.Clamp(Mathf.RoundToInt((wx+450)/5),0,180),iz=Mathf.Clamp(Mathf.RoundToInt((wz+450)/5),0,180);
                    colors.Add(colors[Mathf.Min(iz*181+ix,source.vertexCount-1)]);
                    if(x==NX||z==NZ)continue;
                    int a=start+z*(NX+1)+x,b=a+NX+1;
                    if(!IsEntranceVoid(wx+.0833f,wz+.0833f)){tr.Add(a);tr.Add(b);tr.Add(a+1);}
                    if(!IsEntranceVoid(wx+.1667f,wz+.1667f)){tr.Add(a+1);tr.Add(b);tr.Add(b+1);}
                }
                var terrain=SaveMesh("CaveSurfaceTerrain",v,tr,uv,colors);
                Undo.RecordObjects(new Object[]{ground.GetComponent<MeshFilter>(),ground.GetComponent<MeshCollider>()},"Restore surface and open cave mouth");
                ground.GetComponent<MeshFilter>().sharedMesh=terrain;ground.GetComponent<MeshCollider>().sharedMesh=terrain;

                var lake=new Facets(1);var center=new Vector3(0,-31.75f,0);
                for(int i=0;i<96;i++)
                {
                    float a=i/96f*Mathf.PI*2,b=(i+1)/96f*Mathf.PI*2;
                    float Radius(float angle)=>2.1f+Mathf.Sin(angle*3+.7f)*.10f+Mathf.Sin(angle*7)*.05f;
                    lake.Triangle(center,center+new Vector3(Mathf.Cos(b),0,Mathf.Sin(b))*Radius(b),center+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*Radius(a));
                }
                MeshObject("CH4 • hidden cavern lake",root.transform,lake.Save("CaveMethaneSurface"),new[]{methane},false);
                var rng=new System.Random(87133);var boulder=RockMesh();
                // Rock masses grow out of the walls, leaving the central walking space clear.
                for(int i=0;i<64;i++)
                {
                    float t=(i+.7f)/66f;var p=Route(t);int side=i%2==0?-1:1;
                    var rock=MeshObject("Rock • wall outcrop",root.transform,boulder,new[]{stone[i%stone.Length]},true);
                    rock.transform.localPosition=p+Right(t)*(side*Width(t)*1.03f)+Vector3.up*(.9f+(float)rng.NextDouble()*Height(t)*.45f);
                    rock.transform.localRotation=Quaternion.Euler((float)rng.NextDouble()*90,(float)rng.NextDouble()*180,(float)rng.NextDouble()*90);
                    rock.transform.localScale=new Vector3(1.1f+(float)rng.NextDouble(),1.2f+(float)rng.NextDouble()*1.4f,.8f+(float)rng.NextDouble());
                }
                var spires=new Facets(stone.Length);
                for(int i=0;i<38;i++)
                {
                    float t=.12f+i*.022f;float h=Height(t);
                    var p=Route(t)+Right(t)*(Mathf.Sin(i*2.37f)*Width(t)*.65f)+Vector3.up*(h*.94f);
                    Spire(spires,p,Mathf.Min(h-2.8f,.65f+(float)rng.NextDouble()*1.3f),.45f+(float)rng.NextDouble()*.45f,i);
                }
                MeshObject("Rock • broken ceiling formations",root.transform,spires.Save("CaveCeilingSpires"),stone,true);
                var pockets=new List<Transform>();float[] sites={.08f,.18f,.29f,.40f,.50f,.59f,.68f,.77f,.85f,.94f};
                for(int i=0;i<sites.Length;i++)
                {
                    float t=sites[i];var p=Route(t)+Vector3.up*1.05f;
                    var bubble=GameObject.CreatePrimitive(PrimitiveType.Sphere);bubble.name="Oxygen pocket "+(i+1);
                    bubble.transform.SetParent(root.transform,false);bubble.transform.localPosition=p;bubble.transform.localScale=Vector3.one*2.4f;
                    Object.DestroyImmediate(bubble.GetComponent<Collider>());
                    var renderer=bubble.GetComponent<Renderer>();renderer.sharedMaterial=oxygen;renderer.shadowCastingMode=ShadowCastingMode.Off;
                    pockets.Add(bubble.transform);
                    AddLight("O2 • scattered light",root.transform,p+Vector3.up*.5f,new Color(.45f,.75f,.85f),i%3==0?10:6,12);
                    var crystal=MeshObject("Turquoise mineral seam",root.transform,boulder,new[]{mineral},false);
                    crystal.transform.localPosition=Route(t)+Right(t)*(i%2==0?-1:1)*Width(t)*.92f+Vector3.up*.7f;
                    crystal.transform.localScale=new Vector3(.18f,.5f,.17f);
                }
                mine.oxygenPockets=pockets.ToArray();
                AddLight("CH4 • reflected pool light",root.transform,new Vector3(0,-28.3f,-.5f),new Color(.17f,.78f,.77f),12,15);
                AddLight("Cave • warm stone reflection",root.transform,Route(.46f)+Vector3.up*3,new Color(.98f,.56f,.32f),8,12);
                // An exposed jagged lip frames the small mouth in the lunar surface.
                for(int i=0;i<13;i++)
                {
                    float t=.02f+i*.009f;int side=i%2==0?-1:1;
                    var rock=MeshObject("Entrance • jagged rock lip",root.transform,boulder,new[]{stone[i%stone.Length]},true);
                    rock.transform.localPosition=Route(t)+Right(t)*Width(t)*side+Vector3.up;
                    rock.transform.localRotation=Quaternion.Euler(i*31,i*67,i*19);rock.transform.localScale=new Vector3(1.6f,1.8f,1.4f);
                }
                // Surround the exposed portal with a broken rock outcrop, hiding the thin tunnel lip.
                // These masses sit above the inner roof, so they do not narrow the walking route.
                for(int row=0;row<8;row++)for(int side=-2;side<=2;side++)
                {
                    float t=.008f+row*.022f;
                    var p=Route(t)+Right(t)*(side*Width(t)*.57f);
                    p.y+=Height(t)*(1-.13f*Mathf.Abs(side))+1.9f;
                    var rock=MeshObject("Entrance • fractured rock mass",root.transform,boulder,new[]{stone[(row+Mathf.Abs(side))%stone.Length]},true);
                    rock.transform.localPosition=p;
                    rock.transform.localRotation=Quaternion.Euler(row*11,side*31+row*41,side*9);
                    rock.transform.localScale=new Vector3(3.3f+Mathf.Sin(row*3+side)*.4f,3.2f,3.1f+Mathf.Cos(row+side)*.3f);
                }
                for(int row=0;row<6;row++)for(int side=-1;side<=1;side+=2)
                {
                    float t=.012f+row*.028f;
                    var p=Route(t)+Right(t)*(side*(Width(t)+3.2f));
                    var world=root.transform.TransformPoint(p);
                    p.y=Original(world.x,world.z)-entryY+.9f;
                    var rock=MeshObject("Entrance • buried rock shoulder",root.transform,boulder,new[]{stone[(row+2)%stone.Length]},true);
                    rock.transform.localPosition=p;rock.transform.localRotation=Quaternion.Euler(0,row*43+side*19,0);
                    rock.transform.localScale=new Vector3(5.2f,6.2f,5.2f);
                }
                var entrance=root.transform.TransformPoint(Route(0));
                for(int i=0;i<7;i++)
                {
                    var p=Vector3.Lerp(new Vector3(25,0,-20),entrance,i/6f);p.y=Original(p.x,p.z);
                    var marker=MeshObject("Approach • amber marker",root.transform,boulder,new[]{amber},false);
                    marker.transform.localPosition=p-root.transform.position+Vector3.up*.25f;marker.transform.localScale=new Vector3(.13f,.32f,.13f);
                }
                CaveRockKitBuilder.ApplyModels(mine);
                CaveRockKitBuilder.InstallRubble(mine);
                CaveRockKitBuilder.InstallEntranceRubble(mine);
                ArrangeOxygenPockets();
                EditorUtility.SetDirty(mine);Physics.SyncTransforms();AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(director.gameObject.scene);EditorSceneManager.SaveScene(director.gameObject.scene);
                return $"Cave saved: 32m depth, {Sections} uneven sections, enclosed ceiling, 10 oxygen pockets. Entrance {entrance}.";
            }
            finally{Object.DestroyImmediate(sampler);}
        }
        [MenuItem("Mission Moon/Move oxygen pockets into wall corners")]
        public static string ArrangeOxygenPockets()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Exit Play mode first.");
            var mine=Object.FindAnyObjectByType<MethaneMine>();
            if(!mine)throw new InvalidOperationException("Build the cave first.");
            float[] sites={.08f,.18f,.29f,.40f,.50f,.59f,.68f,.77f,.85f,.94f};
            var hits=new RaycastHit[mine.oxygenPockets.Length];
            Physics.SyncTransforms();
            // Cast against actual rock faces, including the outcrops, rather than assuming a tunnel width.
            for(int i=0;i<hits.Length;i++)
            {
                float nearest=float.PositiveInfinity;
                for(int attempt=0;attempt<9&&float.IsInfinity(nearest);attempt++)
                {
                    float t=Mathf.Clamp01(sites[i%sites.Length]+(attempt%3-1)*.006f);int side=i%2==0?-1:1;
                    var origin=mine.transform.TransformPoint(Route(t)+Vector3.up*(1.4f+i%3*.12f+attempt/3*.4f));
                    var forward=(Route(Mathf.Min(1,t+.003f))-Route(Mathf.Max(0,t-.003f))).normalized;
                    var direction=mine.transform.TransformDirection((Right(t)*side+forward*(i%3-1)*.25f).normalized);
                    foreach(var hit in Physics.RaycastAll(origin,direction,Width(t)*2+5,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                        if(hit.collider.transform.IsChildOf(mine.transform)&&!hit.collider.GetComponentInParent<CaveRubbleRock>()&&hit.distance>1.2f&&Mathf.Abs(hit.normal.y)<.82f&&hit.distance<nearest)
                        {hits[i]=hit;nearest=hit.distance;}
                }
                if(float.IsInfinity(nearest))throw new InvalidOperationException("No reachable wall for oxygen pocket "+(i+1));
            }
            var lights=new List<Light>();
            foreach(var light in mine.GetComponentsInChildren<Light>(true))if(light.name=="O2 • scattered light")lights.Add(light);
            var seams=new List<Transform>();
            foreach(var child in mine.GetComponentsInChildren<Transform>(true))if(child.name=="Turquoise mineral seam")seams.Add(child);
            for(int i=0;i<hits.Length;i++)
            {
                var hit=hits[i];var bubble=mine.oxygenPockets[i];
                Undo.RecordObject(bubble,"Attach oxygen pocket to wall corner");
                bubble.SetPositionAndRotation(hit.point+hit.normal*.08f,Quaternion.LookRotation(hit.normal,Vector3.up));
                bubble.localScale=new Vector3(1.85f,1.9f,1.1f)*(.92f+i%3*.07f);
                if(i<lights.Count)
                {
                    Undo.RecordObject(lights[i].transform,"Move pocket light");
                    lights[i].transform.position=bubble.position+hit.normal*.65f+Vector3.up*.15f;
                }
                if(i<seams.Count)
                {
                    Undo.RecordObject(seams[i],"Move wall mineral seam");
                    var tangent=Vector3.Cross(Vector3.up,hit.normal).normalized;
                    seams[i].SetPositionAndRotation(hit.point+tangent*.65f-Vector3.up*.35f+hit.normal*.04f,Quaternion.LookRotation(hit.normal,Vector3.up));
                }
                EditorUtility.SetDirty(bubble);
            }
            EditorUtility.SetDirty(mine);EditorSceneManager.MarkSceneDirty(mine.gameObject.scene);
            EditorSceneManager.SaveScene(mine.gameObject.scene);
            return $"Attached {hits.Length} oxygen pockets to rock faces; passage stays clear.";
        }
        public static Vector3 Route(float t)
        {
            var p=RawRoute(t);
            // Grade follows travelled distance: tight horizontal bends cannot create steep floor lips.
            p.y=-32*Mathf.Min(1,ArcAt(t)/ArcAt(.8f));
            if(t<.8f)p.y+=Mathf.Sin(t*24)*.3f*Mathf.Sin(t/.8f*Mathf.PI);
            return p;
        }
        static float[] BuildArc()
        {
            var arc=new float[513];var before=RawRoute(0);before.y=0;
            for(int i=1;i<arc.Length;i++)
            {
                var next=RawRoute(i/512f);next.y=0;
                arc[i]=arc[i-1]+Vector3.Distance(before,next);before=next;
            }
            return arc;
        }
        static float ArcAt(float t)
        {float f=Mathf.Clamp01(t)*512;int i=Mathf.Min(511,Mathf.FloorToInt(f));return Mathf.Lerp(Arc[i],Arc[i+1],f-i);}
        static Vector3 RawRoute(float t)
        {
            float f=Mathf.Clamp01(t)*(Knots.Length-1);int i=Mathf.Min(Mathf.FloorToInt(f),Knots.Length-2);f-=i;
            var a=Knots[Mathf.Max(0,i-1)];var b=Knots[i];var c=Knots[i+1];var d=Knots[Mathf.Min(Knots.Length-1,i+2)];
            return .5f*(2*b+(-a+c)*f+(2*a-5*b+4*c-d)*f*f+(-a+3*b-3*c+d)*f*f*f);
        }
        static float Sample(float[] values,float t)
        {
            float f=Mathf.Clamp01(t)*(values.Length-1);int i=Mathf.Min(Mathf.FloorToInt(f),values.Length-2);
            return Mathf.Lerp(values[i],values[i+1],Mathf.SmoothStep(0,1,f-i));
        }
        static Vector3 Right(float t)
        {var d=Route(Mathf.Min(1,t+.002f))-Route(Mathf.Max(0,t-.002f));d.y=0;return Vector3.Cross(Vector3.up,d.normalized);}
        static float Width(float t)=>Sample(Widths,t)*(1+.05f*Mathf.Sin(t*61));
        static float Height(float t)=>Sample(Heights,t);
        static void Spire(Facets mesh,Vector3 origin,float length,float radius,int seed)
        {
            var tip=origin+new Vector3(Mathf.Sin(seed*3)*.3f,-length,Mathf.Cos(seed*2)*.25f);
            for(int i=0;i<6;i++)
            {
                float a=i/6f*Mathf.PI*2,b=(i+1)/6f*Mathf.PI*2;
                var p=origin+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*radius*(.8f+.2f*Mathf.Sin(seed+i));
                var q=origin+new Vector3(Mathf.Cos(b),0,Mathf.Sin(b))*radius*(.8f+.2f*Mathf.Sin(seed+i+1));mesh.Triangle(p,tip,q);
            }
        }
        static Mesh RockMesh()
        {
            float g=(1+Mathf.Sqrt(5))/2;
            var p=new[]{new Vector3(-1,g,0),new Vector3(1,g,0),new Vector3(-1,-g,0),new Vector3(1,-g,0),new Vector3(0,-1,g),new Vector3(0,1,g),new Vector3(0,-1,-g),new Vector3(0,1,-g),new Vector3(g,0,-1),new Vector3(g,0,1),new Vector3(-g,0,-1),new Vector3(-g,0,1)};
            int[] tr={0,11,5,0,5,1,0,1,7,0,7,10,0,10,11,1,5,9,5,11,4,11,10,2,10,7,6,7,1,8,3,9,4,3,4,2,3,2,6,3,6,8,3,8,9,4,9,5,2,4,11,6,2,10,8,6,7,9,8,1};
            for(int i=0;i<p.Length;i++)p[i]=p[i].normalized*(.83f+.17f*Mathf.Sin(i*4.87f));
            var mesh=new Facets(1);for(int i=0;i<tr.Length;i+=3)mesh.Triangle(p[tr[i]],p[tr[i+1]],p[tr[i+2]]);return mesh.Save("CaveAngularRock");
        }
        sealed class Facets
        {
            readonly List<Vector3> vertices=new List<Vector3>();readonly List<int>[] triangles;
            public Facets(int count){triangles=new List<int>[count];for(int i=0;i<count;i++)triangles[i]=new List<int>();}
            public void Triangle(Vector3 a,Vector3 b,Vector3 c)
            {
                int first=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);var p=(a+b+c)/3;
                float n=Mathf.PerlinNoise(p.x*.08f+p.y*.07f+12,p.z*.08f+8);
                int m=Mathf.Clamp(Mathf.FloorToInt(n*triangles.Length),0,triangles.Length-1);
                triangles[m].Add(first);triangles[m].Add(first+1);triangles[m].Add(first+2);
            }
            public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d){Triangle(a,b,c);Triangle(a,c,d);}
            public Mesh Save(string name)
            {
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+name+".asset");
                if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,Folder+name+".asset");}
                mesh.Clear();mesh.indexFormat=IndexFormat.UInt32;mesh.name=name;mesh.SetVertices(vertices);mesh.subMeshCount=triangles.Length;
                for(int i=0;i<triangles.Length;i++)mesh.SetTriangles(triangles[i],i);
                var uv=new List<Vector2>();
                for(int i=0;i<vertices.Count;i+=3)
                {
                    var normal=Vector3.Cross(vertices[i+1]-vertices[i],vertices[i+2]-vertices[i]).normalized;
                    for(int j=0;j<3;j++)
                    {
                        var p=vertices[i+j];
                        uv.Add(Mathf.Abs(normal.y)>.6f?new Vector2(p.x,p.z)*.6f:Mathf.Abs(normal.x)>Mathf.Abs(normal.z)?new Vector2(p.z,p.y)*.6f:new Vector2(p.x,p.y)*.6f);
                    }
                }
                mesh.SetUVs(0,uv);mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);return mesh;
            }
        }
        static Mesh SaveMesh(string name,List<Vector3> v,List<int> t,List<Vector2> uv,List<Color> colors)
        {
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+name+".asset");
            if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,Folder+name+".asset");}
            mesh.Clear();mesh.indexFormat=IndexFormat.UInt32;mesh.name=name;mesh.SetVertices(v);mesh.SetTriangles(t,0);mesh.SetUVs(0,uv);mesh.SetColors(colors);
            mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);return mesh;
        }
        static GameObject MeshObject(string name,Transform parent,Mesh mesh,Material[] materials,bool collision)
        {
            var go=new GameObject(name);go.transform.SetParent(parent,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterials=materials;
            if(collision)go.AddComponent<MeshCollider>().sharedMesh=mesh;return go;
        }
        static Material Mat(string name,Color color,bool emissive=false,string shader="Universal Render Pipeline/Lit")
        {
            var found=Shader.Find(shader);if(!found)throw new InvalidOperationException("Missing shader "+shader);
            string path=Folder+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat){mat=new Material(found);AssetDatabase.CreateAsset(mat,path);}
            mat.shader=found;mat.SetColor("_BaseColor",color);if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",.1f);
            if(emissive){mat.EnableKeyword("_EMISSION");mat.SetColor("_EmissionColor",color*1.5f);}EditorUtility.SetDirty(mat);return mat;
        }
        static void AddLight(string name,Transform parent,Vector3 p,Color color,float intensity,float range)
        {
            var light=new GameObject(name).AddComponent<Light>();light.transform.SetParent(parent,false);light.transform.localPosition=p;
            light.type=LightType.Point;light.color=color;light.intensity=intensity;light.range=range;light.shadows=LightShadows.None;
        }
    }
}
