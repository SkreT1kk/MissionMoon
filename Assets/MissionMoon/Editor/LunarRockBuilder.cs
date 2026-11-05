using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace MissionMoon.Editor
{
    public static class LunarRockBuilder
    {
        const string Models="Assets/MissionMoon/Models/LunarRocks";
        const string Prefabs="Assets/MissionMoon/Prefabs/LunarRocks";
        static readonly string[] Basalt={"MM_Basalt_A","MM_Basalt_B","MM_Basalt_C","MM_Basalt_D","MM_Basalt_E","MM_Basalt_F"};
        static readonly string[] Iron={"MM_IronOre_A","MM_IronOre_B","MM_IronOre_C","MM_IronOre_D"};
        static readonly string[] Groups={"Moon • scattered rocks","Crater • route rock clusters","Rocks • jammed air filter"};

        [MenuItem("Mission Moon/Rocks/Import Blender rock kit")]
        static void ImportMenu() => Debug.Log(ImportKit());
        public static string ImportKit()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode before updating rock assets.");
            Directory.CreateDirectory(Prefabs);Directory.CreateDirectory(Models+"/Materials");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            string matPath=Models+"/Materials/LunarRockSurface.mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if(!material){material=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(material,matPath);}
            material.SetColor("_BaseColor",new Color(.18f,.235f,.285f));
            material.SetTexture("_BaseMap",null);material.SetTexture("_BumpMap",null);material.SetTexture("_MetallicGlossMap",null);
            material.SetFloat("_Metallic",.015f);material.SetFloat("_Smoothness",.10f);
            material.DisableKeyword("_NORMALMAP");material.DisableKeyword("_METALLICSPECGLOSSMAP");material.enableInstancing=true;
            string oreMatPath=Models+"/Materials/LunarIronSurface.mat";
            var oreMaterial=AssetDatabase.LoadAssetAtPath<Material>(oreMatPath);
            if(!oreMaterial){oreMaterial=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(oreMaterial,oreMatPath);}
            oreMaterial.SetColor("_BaseColor",new Color(.46f,.245f,.08f));oreMaterial.SetFloat("_Metallic",.12f);oreMaterial.SetFloat("_Smoothness",.20f);oreMaterial.enableInstancing=true;
            EditorUtility.SetDirty(oreMaterial);
            EditorUtility.SetDirty(material);
            foreach(string id in Basalt.Concat(Iron))
            {
                string path=Models+"/"+id+".fbx";
                var importer=(ModelImporter)AssetImporter.GetAtPath(path);
                if(!importer)throw new FileNotFoundException("Missing Blender export",path);
                importer.importAnimation=false;importer.bakeAxisConversion=true;importer.useFileScale=true;
                importer.importNormals=ModelImporterNormals.Import;importer.importTangents=ModelImporterTangents.CalculateMikk;
                importer.materialImportMode=ModelImporterMaterialImportMode.None;importer.isReadable=true;
                importer.SaveAndReimport();
                var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var root=new GameObject(id);root.SetActive(false);
                try
                {
                    var visual=(GameObject)PrefabUtility.InstantiatePrefab(model);visual.transform.SetParent(root.transform,false);
                    // Preserve the FBX root's axis-conversion rotation: its meshes remain in FBX local coordinates.
                    visual.transform.localPosition=Vector3.zero;visual.transform.localScale=Vector3.one;
                    foreach(var nested in visual.GetComponentsInChildren<LODGroup>(true))UnityEngine.Object.DestroyImmediate(nested);
                    var renderers=visual.GetComponentsInChildren<MeshRenderer>(true);
                    foreach(var r in renderers){r.gameObject.SetActive(true);r.enabled=true;r.sharedMaterials=Enumerable.Range(0,r.GetComponent<MeshFilter>().sharedMesh.subMeshCount).Select(i=>i==1&&id.Contains("IronOre")?oreMaterial:material).ToArray();}
                    var lods=new LOD[3];float[] heights={.14f,.045f,.009f};
                    MeshFilter collisionMesh=null;
                    for(int level=0;level<3;level++)
                    {
                        var renderer=renderers.Single(r=>r.name.EndsWith("_LOD"+level,StringComparison.Ordinal));
                        lods[level]=new LOD(heights[level],new Renderer[]{renderer});
                        if(level==1)collisionMesh=renderer.GetComponent<MeshFilter>();
                    }
                    var collision=new GameObject("Collision • simplified fracture mesh");collision.transform.SetParent(collisionMesh.transform.parent,false);
                    collision.transform.localPosition=collisionMesh.transform.localPosition;collision.transform.localRotation=collisionMesh.transform.localRotation;collision.transform.localScale=collisionMesh.transform.localScale;
                    collision.AddComponent<MeshCollider>().sharedMesh=collisionMesh.sharedMesh;
                    var lod=root.AddComponent<LODGroup>();lod.SetLODs(lods);lod.fadeMode=LODFadeMode.CrossFade;lod.animateCrossFading=true;lod.RecalculateBounds();
                    var data=root.AddComponent<LunarRock>();data.variantId=id;
                    data.resource=id.Contains("IronOre")?LunarRock.Resource.IronOre:LunarRock.Resource.Stone;
                    data.ironYield=data.resource==LunarRock.Resource.IronOre?8:0;
                    data.ironDropModel=data.ironYield>0?AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MissionMoon/Generated/ResourceKit/MM_IronChunk_1.prefab"):null;
                    root.SetActive(true);PrefabUtility.SaveAsPrefabAsset(root,Prefabs+"/"+id+".prefab");
                }
                finally{UnityEngine.Object.DestroyImmediate(root);}
            }
            AssetDatabase.SaveAssets();return "Imported 6 cartoon basalt + 4 iron ore prefabs, matte URP materials, 3 LODs each.";
        }

        static void ConfigureTexture(string path,bool normal,bool sRGB)
        {
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);if(!importer)throw new FileNotFoundException(path);
            importer.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
            importer.sRGBTexture=sRGB;importer.mipmapEnabled=true;importer.maxTextureSize=2048;
            importer.textureCompression=TextureImporterCompression.CompressedHQ;importer.anisoLevel=4;
            if(normal)importer.convertToNormalmap=false;
            importer.SaveAndReimport();
        }

        static GameObject Asset(string id)
        {
            var p=AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs+"/"+id+".prefab");
            if(!p)throw new InvalidOperationException("Import the Blender rock kit first: Mission Moon/Rocks/Import Blender rock kit");
            return p;
        }
        static bool InRockGroup(Transform t)
        {for(;t;t=t.parent)if(Groups.Contains(t.name))return true;return false;}
        static uint Hash(string text){uint h=2166136261;foreach(char c in text)h=(h^c)*16777619;return h;}
        static Bounds LocalBounds(GameObject prefab)
        {
            var renderer=prefab.GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name.EndsWith("_LOD0",StringComparison.Ordinal));
            var f=renderer.GetComponent<MeshFilter>();var source=f.sharedMesh.bounds;
            Matrix4x4 matrix=prefab.transform.worldToLocalMatrix*f.transform.localToWorldMatrix;
            var b=new Bounds(matrix.MultiplyPoint3x4(source.center),Vector3.zero);
            for(int i=0;i<8;i++)b.Encapsulate(matrix.MultiplyPoint3x4(source.center+Vector3.Scale(source.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));
            return b;
        }

        [MenuItem("Mission Moon/Rocks/Replace spheres in active scene")]
        static void ReplaceMenu() => Debug.Log(ReplaceSceneRocks());
        public static string ReplaceSceneRocks()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode before replacing scene rocks.");
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var ground=scene.GetRootGameObjects().Single(g=>g.name=="Moon • crater field").GetComponent<MeshCollider>();
            var targets=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MeshFilter>(true))
                .Where(f=>f.sharedMesh&&f.sharedMesh.name=="Sphere"&&InRockGroup(f.transform)&&!f.GetComponentInParent<LunarRock>()).ToArray();
            int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Replace spherical lunar rocks");int replaced=0,ore=0,quest=0;
            foreach(var old in targets)
            {
                if(old.name=="Wedging stone") {ApplyQuestVisual(old.gameObject);quest++;continue;}
                string key=old.name+"/"+old.transform.position.ToString("F3");uint seed=Hash(key);
                float diameter=Mathf.Max(Mathf.Abs(old.transform.lossyScale.x),Mathf.Abs(old.transform.lossyScale.z));
                bool iron=diameter>.7f&&seed%100<19;string id=iron?Iron[(seed/17)%Iron.Length]:Basalt[(seed/13)%Basalt.Length];
                var prefab=Asset(id);var bounds=LocalBounds(prefab);float size=diameter/Mathf.Max(bounds.size.x,bounds.size.z);
                var position=old.transform.position;var normal=Vector3.up;
                if(ground.Raycast(new Ray(new Vector3(position.x,1000,position.z),Vector3.down),out var hit,2000))
                {position=hit.point;normal=Vector3.RotateTowards(Vector3.up,hit.normal,22*Mathf.Deg2Rad,0);}
                var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);Undo.RegisterCreatedObjectUndo(go,"Place Blender rock");
                go.name=(iron?"Iron ore • ":"Basalt • ")+old.name;go.transform.SetParent(old.transform.parent,true);
                go.transform.SetSiblingIndex(old.transform.GetSiblingIndex());
                go.transform.SetPositionAndRotation(position-normal*.025f*size,Quaternion.FromToRotation(Vector3.up,normal)*Quaternion.Euler(0,seed%360,0));
                go.transform.localScale=Vector3.one*size;
                var data=go.GetComponent<LunarRock>();data.ironYield=iron?Mathf.Clamp(Mathf.RoundToInt(diameter*4),3,16):0;
                PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);PrefabUtility.RecordPrefabInstancePropertyModifications(data);
                Undo.DestroyObjectImmediate(old.gameObject);replaced++;if(iron)ore++;
            }
            Undo.CollapseUndoOperations(group);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            return $"Replaced {replaced} field/route spheres ({ore} iron deposits), updated {quest} quest-rock visuals, preserved quest colliders.";
        }

        public static void ApplyQuestVisual(GameObject stone)
        {
            // Preserve the trap's GameObjects, poses and colliders so the filter puzzle keeps its authored clearance.
            var filter=stone.GetComponent<MeshFilter>();if(!filter)return;
            var model=Asset(Basalt[Hash(stone.transform.position.ToString("F3"))%Basalt.Length]);
            var source=model.GetComponentsInChildren<MeshFilter>(true).Single(f=>f.name.EndsWith("_LOD0",StringComparison.Ordinal));
            var b=LocalBounds(model);
            Matrix4x4 meshToPrefab=model.transform.worldToLocalMatrix*source.transform.localToWorldMatrix;
            Matrix4x4 local=Matrix4x4.Scale(new Vector3(1/b.size.x,1/b.size.y,1/b.size.z))*Matrix4x4.Translate(-b.center)*meshToPrefab;
            var combine=new CombineInstance{mesh=source.sharedMesh,transform=local};
            var mesh=new Mesh{name="QuestBasalt_"+Hash(stone.transform.position.ToString("F3"))};mesh.CombineMeshes(new[]{combine},true,true);mesh.RecalculateBounds();
            string folder=Models+"/QuestMeshes";Directory.CreateDirectory(folder);
            string path=folder+"/QuestBasalt_"+Hash(stone.transform.position.ToString("F3"))+".asset";
            var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(existing){EditorUtility.CopySerialized(mesh,existing);EditorUtility.SetDirty(existing);UnityEngine.Object.DestroyImmediate(mesh);mesh=existing;}else AssetDatabase.CreateAsset(mesh,path);
            Undo.RecordObject(filter,"Replace trap rock visual");filter.sharedMesh=mesh;
            var renderer=stone.GetComponent<MeshRenderer>();Undo.RecordObject(renderer,"Update trap rock material");renderer.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(Models+"/Materials/LunarRockSurface.mat");
        }

        public static void CreateScatter(Func<float,float,float> height)
        {
            var root=new GameObject("Moon • scattered rocks");UnityEngine.Random.InitState(831);
            for(int i=0;i<180;i++)
            {
                float x=UnityEngine.Random.Range(-190f,190),z=UnityEngine.Random.Range(-190f,190);if(new Vector2(x,z).magnitude<20)continue;
                float s=UnityEngine.Random.Range(.3f,2.8f);float vertical=UnityEngine.Random.Range(.5f,1);var oldRotation=UnityEngine.Random.rotation;
                bool iron=i%7==0&&s>.7f;string id=iron?Iron[i%Iron.Length]:Basalt[i%Basalt.Length];var prefab=Asset(id);var b=LocalBounds(prefab);
                var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab);go.name=(iron?"Iron ore ":"Basalt ")+i;go.transform.SetParent(root.transform,false);
                go.transform.position=new Vector3(x,height(x,z)-.03f,z);go.transform.rotation=Quaternion.Euler(0,oldRotation.eulerAngles.y,0);go.transform.localScale=Vector3.one*(s/Mathf.Max(b.size.x,b.size.z));
            }
        }
    }
}
