using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;

namespace MissionMoon.Editor
{
    public static class CaveRockKitBuilder
    {
        const string Source="Assets/MissionMoon/Models/CaveRockKit/";
        const string Generated="Assets/MissionMoon/Generated/CaveRockKit/";
        public static Mesh Rock(int index)=>AssetDatabase.LoadAssetAtPath<Mesh>(Generated+$"CaveRock_{index%6+1:00}.asset");

        [MenuItem("Mission Moon/Cave/Import Blender rocks")]
        public static string Import()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play mode first.");
            System.IO.Directory.CreateDirectory(Generated);AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var importer=AssetImporter.GetAtPath(Source+"CaveRockKit.fbx") as ModelImporter;
            if(!importer)throw new InvalidOperationException("Generate CaveRockKit in Blender first.");
            importer.importAnimation=false;importer.bakeAxisConversion=true;importer.useFileScale=true;
            importer.materialImportMode=ModelImporterMaterialImportMode.None;importer.isReadable=true;
            importer.importNormals=ModelImporterNormals.Import;importer.importTangents=ModelImporterTangents.CalculateMikk;
            importer.SaveAndReimport();
            var instance=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Source+"CaveRockKit.fbx"));
            instance.hideFlags=HideFlags.HideAndDontSave;
            try
            {
                for(int i=0;i<6;i++)
                {
                    string name=$"CaveRock_{i+1:00}";
                    var filter=instance.GetComponentsInChildren<MeshFilter>().Single(f=>f.name==name);
                    var src=filter.sharedMesh;var matrix=filter.transform.localToWorldMatrix;
                    var vertices=src.vertices.Select(v=>matrix.MultiplyVector(v)).ToArray();
                    var bounds=new Bounds(vertices[0],Vector3.zero);foreach(var vertex in vertices)bounds.Encapsulate(vertex);
                    float scale=.9f/Mathf.Max(bounds.extents.x,bounds.extents.y,bounds.extents.z);
                    for(int j=0;j<vertices.Length;j++)vertices[j]=(vertices[j]-bounds.center)*scale;
                    var mesh=Rock(i);
                    if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,Generated+name+".asset");}
                    mesh.Clear();mesh.name=name;mesh.vertices=vertices;mesh.triangles=src.triangles;mesh.uv=src.uv;
                    mesh.normals=src.normals.Select(n=>matrix.inverse.transpose.MultiplyVector(n).normalized).ToArray();
                    mesh.RecalculateTangents();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
                }
            }
            finally{Object.DestroyImmediate(instance);}
            foreach(string name in new[]{"CaveStone_Detail","CaveStone_Normal"})
            {
                var texture=(TextureImporter)AssetImporter.GetAtPath(Source+name+".png");
                texture.textureType=name.EndsWith("Normal")?TextureImporterType.NormalMap:TextureImporterType.Default;
                texture.sRGBTexture=false;texture.wrapMode=TextureWrapMode.Repeat;texture.mipmapEnabled=true;
                texture.maxTextureSize=256;texture.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();return "Imported six Blender fracture-rock meshes with UVs and subtle stone textures.";
        }

        public static void ApplyModels(MethaneMine mine)
        {
            if(!Rock(0))return;
            int index=0;
            foreach(var filter in mine.GetComponentsInChildren<MeshFilter>(true))
            {
                if(filter.name!="Rock • wall outcrop"&&!filter.name.StartsWith("Entrance •",StringComparison.Ordinal))continue;
                var mesh=Rock(index++);filter.sharedMesh=mesh;
                var collider=filter.GetComponent<MeshCollider>();if(collider)collider.sharedMesh=mesh;
                EditorUtility.SetDirty(filter);if(collider)EditorUtility.SetDirty(collider);
            }
            string folder="Assets/MissionMoon/Generated/MethaneMine/";
            foreach(var id in AssetDatabase.FindAssets("t:Material",new[]{folder.TrimEnd('/')}))
            {
                var material=AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(id));
                if(!material.name.StartsWith("Cave •",StringComparison.Ordinal)||material.name.Contains("turquoise"))continue;
                material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Source+"CaveStone_Detail.png"));
                material.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Source+"CaveStone_Normal.png"));
                material.SetFloat("_BumpScale",.4f);material.EnableKeyword("_NORMALMAP");
                material.SetFloat("_Smoothness",.08f);EditorUtility.SetDirty(material);
            }
        }

        public static void InstallRubble(MethaneMine mine)
        {
            var previous=mine.transform.Find("Rubble • methane chamber entrance");
            if(previous)Object.DestroyImmediate(previous.gameObject);
            var root=new GameObject("Rubble • methane chamber entrance");root.transform.SetParent(mine.transform,false);
            float t=.81f;var p=MethaneMineBuilder.Route(t);
            var forward=MethaneMineBuilder.Route(t+.003f)-MethaneMineBuilder.Route(t-.003f);forward.y=0;
            root.transform.localPosition=p;root.transform.localRotation=Quaternion.LookRotation(forward);
            // The breakable pile replaces nearby decorative outcrops, so a solid decorative stone
            // cannot hide an otherwise reachable drillable face.
            foreach(var filter in mine.GetComponentsInChildren<MeshFilter>(true))
            {
                if(filter.name!="Rock • wall outcrop")continue;
                var local=root.transform.InverseTransformPoint(filter.transform.position);
                if(Mathf.Abs(local.z)<3.5f&&Mathf.Abs(local.x)<4.5f)filter.gameObject.SetActive(false);
            }
            var barrier=root.AddComponent<CaveRubbleBarrier>();barrier.director=mine.director;barrier.dustMaterial=DustMaterial();
            var rocks=new System.Collections.Generic.List<CaveRubbleRock>();
            string[] materials={"Cave • warm shale","Cave • blue basalt","Cave • rusty seams"};
            for(int row=0;row<3;row++)for(int column=-1;column<=1;column++)
            {
                int index=row*3+column+1;var mesh=Rock(index);
                if(!mesh)throw new InvalidOperationException("Import the Blender rock kit first.");
                var go=new GameObject("Drillable cave rock "+(index+1));go.transform.SetParent(root.transform,false);
                go.transform.localPosition=new Vector3(column*1.65f+Mathf.Sin(index*1.97f)*.12f,.65f+row*1.42f+Mathf.Cos(index*2.31f)*.10f,Mathf.Sin(index*2.7f)*.25f);
                go.transform.localRotation=Quaternion.Euler(Mathf.Sin(index*4.1f)*6,index*51,Mathf.Cos(index*2.5f)*9);
                var target=new Vector3(2.35f*(1+Mathf.Sin(index)*.04f),2.1f,1.8f);
                var size=mesh.bounds.size;go.transform.localScale=new Vector3(target.x/size.x,target.y/size.y,target.z/size.z);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/MissionMoon/Generated/MethaneMine/"+materials[(index+row)%3]+".mat");
                go.AddComponent<MeshCollider>().sharedMesh=mesh;
                var rock=go.AddComponent<CaveRubbleRock>();rock.barrier=barrier;rock.cutsRequired=4;rocks.Add(rock);
            }
            barrier.rocks=rocks.ToArray();mine.rubble=barrier;EditorUtility.SetDirty(mine);EditorUtility.SetDirty(barrier);
        }

        public static void InstallEntranceRubble(MethaneMine mine)
        {
            const string name = "Rubble • sealed cave mouth";
            var previous = mine.transform.Find(name);
            if (previous) Object.DestroyImmediate(previous.gameObject);
            var root = new GameObject(name);
            root.transform.SetParent(mine.transform, false);
            root.transform.localPosition = mine.passageFloor[3];
            var direction = mine.passageFloor[8] - mine.passageFloor[0];
            direction.y = 0;
            root.transform.localRotation = Quaternion.LookRotation(direction);
            var barrier = root.AddComponent<CaveRubbleBarrier>();
            barrier.director = mine.director;
            barrier.dustMaterial = DustMaterial();
            var rocks = new System.Collections.Generic.List<CaveRubbleRock>();
            var material = AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/MissionMoon/Generated/MethaneMine/Cave • blue basalt.mat");
            for (int layer = 0; layer < 2; layer++)
            for (int row = 0; row < 3; row++)
            for (int column = 0; column < (layer == 0 ? 5 : 4); column++)
            {
                int index = rocks.Count;
                var mesh = Rock(index);
                var go = new GameObject("Entrance rock " + (index + 1));
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = new Vector3(
                    (column - (layer == 0 ? 2f : 1.5f)) * 1.65f,
                    .65f + row * 1.5f, layer * 1.1f);
                go.transform.localRotation = Quaternion.Euler(
                    Mathf.Sin(index * 2.1f) * 8, index * 53, Mathf.Cos(index) * 8);
                var size = mesh.bounds.size;
                go.transform.localScale = new Vector3(2.4f / size.x, 2.25f / size.y, 1.8f / size.z);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = material;
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                var rock = go.AddComponent<CaveRubbleRock>();
                rock.barrier = barrier;
                rock.cutsRequired = 6;
                rocks.Add(rock);
            }
            barrier.rocks = rocks.ToArray();
            EditorUtility.SetDirty(barrier);
        }
        static Material DustMaterial()
        {
            string texturePath=Generated+"SoftStoneDust.png";
            if(!System.IO.File.Exists(texturePath))
            {
                var texture=new Texture2D(32,32,TextureFormat.RGBA32,false);var pixels=new Color[1024];
                for(int y=0;y<32;y++)for(int x=0;x<32;x++)
                {float r=new Vector2((x-15.5f)/15.5f,(y-15.5f)/15.5f).magnitude;pixels[y*32+x]=new Color(1,1,1,Mathf.Pow(Mathf.Clamp01(1-r),1.5f));}
                texture.SetPixels(pixels);texture.Apply();System.IO.File.WriteAllBytes(texturePath,texture.EncodeToPNG());Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(texturePath,ImportAssetOptions.ForceSynchronousImport);
                var importer=(TextureImporter)AssetImporter.GetAtPath(texturePath);importer.alphaIsTransparency=true;importer.SaveAndReimport();
            }
            string path=Generated+"Stone dust.mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));AssetDatabase.CreateAsset(mat,path);}
            mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));mat.SetColor("_BaseColor",Color.white);
            mat.SetFloat("_Surface",1);mat.SetFloat("_Blend",0);mat.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);mat.SetFloat("_ZWrite",0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");mat.SetOverrideTag("RenderType","Transparent");mat.renderQueue=3000;
            EditorUtility.SetDirty(mat);return mat;
        }
    }
}
