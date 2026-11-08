using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace MissionMoon.Editor
{
    public static class RoverAndSupplyInstaller
    {
        const string Folder="Assets/MissionMoon/Generated/RoverBreakup/";
        struct Vertex
        {
            public Vector3 p,n;public Vector2 uv;
            public static Vertex Mid(Vertex a,Vertex b)=>new Vertex{p=(a.p+b.p)*.5f,n=(a.n+b.n).normalized,uv=(a.uv+b.uv)*.5f};
        }
        sealed class Chunk
        {
            public List<Vector3> p=new List<Vector3>(),n=new List<Vector3>();
            public List<Vector2> uv=new List<Vector2>();
            public List<int>[] indices;
            public Chunk(int materials){indices=new List<int>[materials];for(int i=0;i<materials;i++)indices[i]=new List<int>();}
            public void Add(Vertex a,Vertex b,Vertex c,int material)
            {
                int i=p.Count;foreach(var v in new[]{a,b,c}){p.Add(v.p);n.Add(v.n);uv.Add(v.uv);}
                indices[material].Add(i);indices[material].Add(i+1);indices[material].Add(i+2);
            }
        }
        [MenuItem("Mission Moon/Install rover breakup and equipment models")]
        public static string Install()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play mode first.");
            System.IO.Directory.CreateDirectory(Folder+"Materials");AssetDatabase.Refresh();
            var rover=Object.FindAnyObjectByType<LunarCargoRover>();
            var breakup=rover.GetComponent<RoverBreakup>();if(!breakup)breakup=Undo.AddComponent<RoverBreakup>(rover.gameObject);
            var pieces=new List<RoverBreakup.Piece>();var materials=new Dictionary<Material,Material>();
            int tread=0;
            var filters=rover.GetComponentsInChildren<MeshFilter>(true).Where(f=>f.sharedMesh&&f.GetComponent<MeshRenderer>())
                .OrderByDescending(f=>f.GetComponent<Renderer>().bounds.size.sqrMagnitude).ThenBy(f=>f.name).ToArray();
            foreach(var filter in filters)
            {
                if(pieces.Count>=184)break;
                if(filter.name.Contains("Chevron tread")&&tread++%12!=0)continue;
                if(filter.name=="MISSION MOON"||filter.name=="MM-06")continue;
                var src=filter.sharedMesh;var vertices=src.vertices;var normals=src.normals;var uv=src.uv;
                var scale=filter.transform.lossyScale;scale=new Vector3(Mathf.Abs(scale.x),Mathf.Abs(scale.y),Mathf.Abs(scale.z));
                var bounds=src.bounds;var worldSize=Vector3.Scale(bounds.size,scale);var counts=Vector3Int.one;
                int longest=worldSize.x>=worldSize.y&&worldSize.x>=worldSize.z?0:worldSize.y>=worldSize.z?1:2;
                counts[longest]=Mathf.Clamp(Mathf.CeilToInt(worldSize[longest]/.65f),1,4);
                for(int axis=0;axis<3;axis++)if(axis!=longest&&worldSize[axis]>1.2f)counts[axis]=2;
                var chunks=new SortedDictionary<int,Chunk>();
                var sourceMaterials=filter.GetComponent<Renderer>().sharedMaterials;
                var mapped=new Material[sourceMaterials.Length];
                for(int i=0;i<mapped.Length;i++)
                {
                    var original=sourceMaterials[i];
                    if(!materials.TryGetValue(original,out var material))
                    {
                        string name=original.name.Replace('/','_').Replace(':','_');string path=Folder+"Materials/"+name+".mat";
                        material=AssetDatabase.LoadAssetAtPath<Material>(path);
                        if(!material){material=new Material(original);AssetDatabase.CreateAsset(material,path);}
                        else material.CopyPropertiesFromMaterial(original);
                        if(material.HasProperty("_Cull"))material.SetFloat("_Cull",0);
                        EditorUtility.SetDirty(material);materials.Add(original,material);
                    }
                    mapped[i]=material;
                }
                Vertex At(int i)=>new Vertex{p=vertices[i],n=normals.Length==vertices.Length?normals[i]:Vector3.up,uv=uv.Length==vertices.Length?uv[i]:Vector2.zero};
                void Triangle(Vertex a,Vertex b,Vertex c,int material,int depth)
                {
                    float ab=Vector3.Scale(b.p-a.p,scale).sqrMagnitude,bc=Vector3.Scale(c.p-b.p,scale).sqrMagnitude,ca=Vector3.Scale(a.p-c.p,scale).sqrMagnitude;
                    if(depth<8&&Mathf.Max(ab,bc,ca)>.65f*.65f)
                    {
                        if(ab>=bc&&ab>=ca){var m=Vertex.Mid(a,b);Triangle(a,m,c,material,depth+1);Triangle(m,b,c,material,depth+1);}
                        else if(bc>=ca){var m=Vertex.Mid(b,c);Triangle(a,b,m,material,depth+1);Triangle(a,m,c,material,depth+1);}
                        else{var m=Vertex.Mid(c,a);Triangle(a,b,m,material,depth+1);Triangle(m,b,c,material,depth+1);}
                        return;
                    }
                    var p=(a.p+b.p+c.p)/3-bounds.min;
                    int x=Mathf.Clamp((int)(p.x/Mathf.Max(.001f,bounds.size.x)*counts.x),0,counts.x-1);
                    int y=Mathf.Clamp((int)(p.y/Mathf.Max(.001f,bounds.size.y)*counts.y),0,counts.y-1);
                    int z=Mathf.Clamp((int)(p.z/Mathf.Max(.001f,bounds.size.z)*counts.z),0,counts.z-1);
                    int key=x+y*counts.x+z*counts.x*counts.y;
                    if(!chunks.TryGetValue(key,out var chunk)){chunk=new Chunk(sourceMaterials.Length);chunks.Add(key,chunk);}
                    chunk.Add(a,b,c,Mathf.Min(material,sourceMaterials.Length-1));
                }
                for(int sub=0;sub<src.subMeshCount;sub++)
                {
                    var indices=src.GetTriangles(sub);
                    for(int i=0;i<indices.Length;i+=3)Triangle(At(indices[i]),At(indices[i+1]),At(indices[i+2]),sub,0);
                }
                foreach(var entry in chunks)
                {
                    if(pieces.Count>=184)break;
                    var chunk=entry.Value;var b=new Bounds(chunk.p[0],Vector3.zero);foreach(var p in chunk.p)b.Encapsulate(p);
                    Vector3 center=b.center;for(int i=0;i<chunk.p.Count;i++)chunk.p[i]-=center;
                    string path=Folder+$"Fragment_{pieces.Count:000}.asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,path);}
                    mesh.Clear();mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;mesh.name=filter.name+" • fragment";
                    mesh.SetVertices(chunk.p);mesh.SetNormals(chunk.n);mesh.SetUVs(0,chunk.uv);mesh.subMeshCount=chunk.indices.Length;
                    for(int i=0;i<chunk.indices.Length;i++)mesh.SetTriangles(chunk.indices[i],i);
                    mesh.RecalculateBounds();mesh.RecalculateTangents();EditorUtility.SetDirty(mesh);
                    pieces.Add(new RoverBreakup.Piece{anchor=filter.transform,mesh=mesh,materials=mapped,localCenter=center});
                }
            }
            breakup.pieces=pieces.ToArray();EditorUtility.SetDirty(breakup);
            InstallSupplyModels();
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(rover.gameObject.scene);EditorSceneManager.SaveScene(rover.gameObject.scene);
            return $"Baked {pieces.Count} rover fragments; furnace and platform models connected.";
        }
        public static void InstallSupplyModels()
        {
            var catalog=Object.FindAnyObjectByType<LunarEconomy>().Catalog;
            SetModel(catalog.Find(SupplyItemId.Furnace),"Assets/Modules/MoonFurnace/MoonFurnace.prefab",new Vector3(1.35f,1.48f,1.15f),.62f);
            SetModel(catalog.Find(SupplyItemId.Platform),"Assets/Modules/FurnaceDock/FurnaceDock.prefab",new Vector3(1.76f,.47f,1.54f),.65f);
            EditorUtility.SetDirty(catalog);
        }
        static void SetModel(SupplyCatalog.Product product,string path,Vector3 footprint,float portableSize)
        {
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(!model)throw new InvalidOperationException("Missing model "+path);
            product.placedModel=model;product.footprint=footprint;
            string packagePath=AssetDatabase.GetAssetPath(product.itemPrefab);
            var root=PrefabUtility.LoadPrefabContents(packagePath);
            try
            {
                var item=root.GetComponent<CarryableItem>();
                if(item.model)Object.DestroyImmediate(item.model);
                var wrapper=new GameObject("Cargo • "+product.id);wrapper.transform.SetParent(root.transform,false);
                var content=(GameObject)PrefabUtility.InstantiatePrefab(model);content.transform.SetParent(wrapper.transform,false);
                // Keep the source prefab's FBX axis conversion, normalize only the wrapper.
                foreach(var c in content.GetComponentsInChildren<Collider>(true))c.enabled=false;
                foreach(var a in content.GetComponentsInChildren<Animator>(true))a.enabled=false;
                foreach(var a in content.GetComponentsInChildren<Animation>(true))a.enabled=false;
                foreach(var l in content.GetComponentsInChildren<Light>(true))l.enabled=false;
                var renderers=content.GetComponentsInChildren<Renderer>(true);var b=renderers[0].bounds;
                foreach(var r in renderers)b.Encapsulate(r.bounds);
                Vector3 center=root.transform.InverseTransformPoint(b.center);
                float scale=portableSize/Mathf.Max(b.size.x,b.size.y,b.size.z);
                wrapper.transform.localScale=Vector3.one*scale;wrapper.transform.localPosition=-center*scale;
                item.model=wrapper;item.gripModel=null;item.heldScale=1;item.grip=new Vector3(0,-portableSize*.2f,0);
                var box=root.GetComponent<BoxCollider>();if(box){box.center=Vector3.zero;box.size=b.size*scale;}
                PrefabUtility.SaveAsPrefabAsset(root,packagePath);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
    }
}
