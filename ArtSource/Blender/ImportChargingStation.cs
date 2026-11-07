if(UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)throw new System.Exception("Expected edit mode");
void Folder(string path){var parts=path.Split('/');string current=parts[0];for(int i=1;i<parts.Length;i++){string next=current+"/"+parts[i];if(!UnityEditor.AssetDatabase.IsValidFolder(next))UnityEditor.AssetDatabase.CreateFolder(current,parts[i]);current=next;}}
string dir="Assets/MissionMoon/Models/ChargingStation";UnityEditor.AssetDatabase.Refresh(UnityEditor.ImportAssetOptions.ForceSynchronousImport);Folder(dir+"/Materials");Folder("Assets/MissionMoon/Prefabs/Stations");
var palette=new (string name,byte r,byte g,byte b,float metal,float rough,float glow)[]{
 ("Ivory",230,221,200,0,.58f,0),("Orange",237,150,63,0,.5f,0),("Teal",49,88,96,0,.58f,0),
 ("Graphite",32,46,53,0,.78f,0),("Alloy",164,181,184,.38f,.4f,0),("Contacts",228,182,107,.4f,.36f,0),
 ("Screen",16,42,50,0,.35f,.12f),("Signal",140,232,204,0,.4f,1.2f),("Label",243,232,208,0,.7f,0)};
var materials=new System.Collections.Generic.Dictionary<string,UnityEngine.Material>();
foreach(var item in palette){string name="Charge_"+item.name,path=dir+"/Materials/"+name+".mat";var m=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(path);if(!m){m=new UnityEngine.Material(UnityEngine.Shader.Find("Universal Render Pipeline/Lit"));UnityEditor.AssetDatabase.CreateAsset(m,path);}var color=new UnityEngine.Color32(item.r,item.g,item.b,255);m.SetColor("_BaseColor",color);m.SetFloat("_Metallic",item.metal);m.SetFloat("_Smoothness",1-item.rough);if(item.glow>0){m.globalIlluminationFlags=UnityEngine.MaterialGlobalIlluminationFlags.BakedEmissive;m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",(UnityEngine.Color)color*item.glow);}UnityEditor.EditorUtility.SetDirty(m);materials.Add(name,m);}
UnityEditor.AssetDatabase.SaveAssets();
var importer=(UnityEditor.ModelImporter)UnityEditor.AssetImporter.GetAtPath(dir+"/MM_ChargingStation.fbx");importer.materialImportMode=UnityEditor.ModelImporterMaterialImportMode.ImportStandard;importer.importAnimation=false;importer.isReadable=false;importer.bakeAxisConversion=true;foreach(var m in materials)importer.AddRemap(new UnityEditor.AssetImporter.SourceAssetIdentifier(typeof(UnityEngine.Material),m.Key),m.Value);importer.SaveAndReimport();
var asset=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(dir+"/MM_ChargingStation.fbx");var instance=(UnityEngine.GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(asset);var root=new UnityEngine.GameObject("ChargingStation");
try{instance.name="Visual";instance.transform.SetParent(root.transform,false);
 var renderers=instance.GetComponentsInChildren<UnityEngine.MeshRenderer>();if(renderers.Any(r=>r.sharedMaterials.Any(m=>!m||m.shader.name!="Universal Render Pipeline/Lit")))throw new System.Exception("Missing URP material");
 var bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);if(bounds.size.y<1.5f||bounds.size.y>1.8f||UnityEngine.Mathf.Abs(bounds.min.y)>.02f)throw new System.Exception("Wrong axes, scale or floor pivot: "+bounds);
 void Box(string name,UnityEngine.Vector3 center,UnityEngine.Vector3 size){var obj=new UnityEngine.GameObject(name);obj.transform.SetParent(root.transform,false);obj.transform.localPosition=center;obj.AddComponent<UnityEngine.BoxCollider>().size=size;}
 Box("Collision base",new UnityEngine.Vector3(0,.17f,0),new UnityEngine.Vector3(1.46f,.34f,.82f));
 Box("Collision rear housing",new UnityEngine.Vector3(0,.82f,.216f),new UnityEngine.Vector3(1.30f,1.19f,.31f));
 Box("Collision console",new UnityEngine.Vector3(0,1.38f,-.025f),new UnityEngine.Vector3(1.39f,.5f,.40f));
 foreach(float x in new[]{-.654f,.654f})Box("Collision outer guide",new UnityEngine.Vector3(x,.69f,.007f),new UnityEngine.Vector3(.064f,.82f,.18f));
 foreach(string name in new[]{"BatteryDock_A","BatteryDock_B","ScreenCenter","ScreenRight","ScreenTop","PowerInput","InteractionPoint"})if(!instance.GetComponentsInChildren<UnityEngine.Transform>().Any(t=>t.name==name))throw new System.Exception("Missing marker "+name);
 string prefabPath="Assets/MissionMoon/Prefabs/Stations/ChargingStation.prefab";if(!UnityEditor.PrefabUtility.SaveAsPrefabAsset(root,prefabPath))throw new System.Exception("Cannot save prefab");
 return new {prefab=prefabPath,renderers=renderers.Length,materials=materials.Count,size=bounds.size.ToString("F3"),floor=bounds.min.y,screen=instance.GetComponentsInChildren<UnityEngine.Transform>().Single(t=>t.name=="ScreenCenter").position.ToString("F3"),triangles=renderers.Sum(r=>r.GetComponent<UnityEngine.MeshFilter>().sharedMesh.triangles.Length/3)};
}finally{UnityEngine.Object.DestroyImmediate(root);}
