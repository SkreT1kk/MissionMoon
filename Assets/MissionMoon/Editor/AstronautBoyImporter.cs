using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MissionMoon.Editor
{
    public static class AstronautBoyImporter
    {
        const string Folder="Assets/MissionMoon/Characters/AstronautBoy";
        [MenuItem("Mission Moon/Import astronaut boy")]
        public static string Build()
        {
            AssetDatabase.Refresh();
            string path=Folder+"/AstronautBoy.fbx";
            var importer=AssetImporter.GetAtPath(path) as ModelImporter;
            if(!importer)throw new InvalidOperationException("Export AstronautBoy.fbx from Blender first.");
            importer.animationType=ModelImporterAnimationType.Generic;importer.importAnimation=true;
            importer.bakeAxisConversion=true;importer.useFileScale=true;importer.SaveAndReimport();
            var clips=importer.defaultClipAnimations;
            foreach(var clip in clips)
            {
                clip.loopTime=new[]{"Walk","WalkBack","StrafeLeft","StrafeRight","Float"}
                    .Contains(clip.name.Split('|').Last());
                clip.loopPose=clip.loopTime;
            }
            importer.clipAnimations=clips;
            importer.SaveAndReimport();
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var instance=UnityEngine.Object.Instantiate(model);instance.name="AstronautBoy";
            try
            {
                foreach(var renderer in instance.GetComponentsInChildren<Renderer>(true))
                {
                    var materials=renderer.sharedMaterials;
                    for(int i=0;i<materials.Length;i++)
                    {
                        var source=materials[i];string name=source?source.name:"Suit_Ivory";
                        string materialPath=Folder+"/"+name+".mat";
                        var m=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                        if(!m){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,materialPath);}
                        Color color=source&&source.HasProperty("_Color")?source.color:new Color(.86f,.82f,.69f);
                        m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",.28f);
                        if(name=="Visor_Opaque")
                        {
                            m.SetFloat("_Metallic",.38f);
                            m.SetFloat("_Smoothness",.81f);
                        }
                        if(name.Contains("Glass"))
                        {
                            m.SetColor("_BaseColor",new Color(.25f,.65f,.8f,.10f));m.SetFloat("_Surface",1);m.SetFloat("_ZWrite",0);
                            m.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);m.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
                            m.SetFloat("_Cull",0);m.SetFloat("_Smoothness",.7f);m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");m.renderQueue=3000;
                        }
                        materials[i]=m;EditorUtility.SetDirty(m);
                    }
                    renderer.sharedMaterials=materials;
                }
                var body = instance.GetComponentInChildren<SkinnedMeshRenderer>();
                BuildPalmViewMesh(body,"L");
                BuildPalmViewMesh(body,"R");
                string prefabPath=Folder+"/AstronautBoy.prefab";
                var prefab=PrefabUtility.SaveAsPrefabAsset(instance,prefabPath);AssetDatabase.SaveAssets();
                Selection.activeObject=prefab;
                int vertices=instance.GetComponentsInChildren<SkinnedMeshRenderer>().Sum(r=>r.sharedMesh.vertexCount);
                return "AstronautBoy prefab saved; "+vertices+" skinned vertices; "+instance.GetComponentsInChildren<Renderer>().Length+" renderers.";
            }
            finally{UnityEngine.Object.DestroyImmediate(instance);}
        }

        static void BuildPalmViewMesh(SkinnedMeshRenderer body, string side)
        {
            var source = body.sharedMesh;
            var bones = body.bones;
            int hand = Array.FindIndex(bones,b => b.name == "Hand."+side);
            int forearm = Array.FindIndex(bones,b => b.name == "Forearm."+side);
            int nozzle = Array.FindIndex(bones,b => b.name == "PalmNozzle."+side);
            if (hand < 0 || forearm < 0) throw new InvalidOperationException("Astronaut palm bones are missing.");
            var origin = bones[hand].position;
            var basis = Quaternion.Inverse(Quaternion.LookRotation(origin-bones[forearm].position,Vector3.forward));
            var wristPose = Quaternion.Euler(-70,0,0);
            var weights = source.boneWeights;
            var vertices = source.vertices;
            var normals = source.normals;
            var skin = source.bindposes.Select((pose,index) => bones[index].localToWorldMatrix*pose).ToArray();
            var indices = new List<int>();
            var remap = new Dictionary<int,int>();
            var slots = new List<int>[source.subMeshCount];
            bool IsArm(int index) => weights[index].boneIndex0 == hand ||
                weights[index].boneIndex0 == forearm || weights[index].boneIndex0 == nozzle;
            Quaternion Pose(int index) => weights[index].boneIndex0 == forearm ? basis : wristPose*basis;
            for (int slot = 0; slot < slots.Length; slot++)
            {
                var triangles = source.GetTriangles(slot);
                var output = slots[slot] = new List<int>();
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    if (!IsArm(triangles[i]) || !IsArm(triangles[i+1]) || !IsArm(triangles[i+2])) continue;
                    for (int corner = 0; corner < 3; corner++)
                    {
                        int index = triangles[i+corner];
                        if (!remap.TryGetValue(index,out int mapped))
                        {
                            mapped = indices.Count;
                            remap.Add(index,mapped);
                            indices.Add(index);
                        }
                        output.Add(mapped);
                    }
                }
            }
            string path = Folder+"/PalmView_"+side+".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            var mesh = existing ? existing : new Mesh { name = "Palm View "+side };
            mesh.Clear();
            mesh.vertices = indices.Select(i => Pose(i)*(skin[weights[i].boneIndex0].MultiplyPoint3x4(vertices[i])-origin)).ToArray();
            mesh.normals = indices.Select(i => Pose(i)*skin[weights[i].boneIndex0].MultiplyVector(normals[i]).normalized).ToArray();
            mesh.subMeshCount = slots.Length;
            for (int slot = 0; slot < slots.Length; slot++) mesh.SetTriangles(slots[slot],slot);
            mesh.RecalculateBounds();
            if (existing) EditorUtility.SetDirty(mesh);
            else AssetDatabase.CreateAsset(mesh,path);
        }
    }
}
