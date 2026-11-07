if(UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)throw new System.Exception("Expected edit mode");
void Folder(string path){string current="Assets";foreach(var part in path.Split('/').Skip(1)){string next=current+"/"+part;if(!UnityEditor.AssetDatabase.IsValidFolder(next))UnityEditor.AssetDatabase.CreateFolder(current,part);current=next;}}
UnityEditor.AssetDatabase.Refresh(UnityEditor.ImportAssetOptions.ForceSynchronousImport);string dir="Assets/MissionMoon/Models/PowerConnectors";Folder(dir+"/Materials");Folder("Assets/MissionMoon/Prefabs/Power");
var palette=new (string name,byte r,byte g,byte b,float metal,float rough,float glow)[]{
 ("Ivory",230,221,200,0,.58f,0),("Orange",237,150,63,0,.5f,0),("Teal",49,88,96,0,.58f,0),
 ("Graphite",32,46,53,0,.78f,0),("Alloy",164,181,184,.38f,.4f,0),("Contacts",228,182,107,.4f,.36f,0),
 ("Signal",140,232,204,0,.4f,1.2f),("Slate",100,113,126,0,.78f,0)};
var materials=new System.Collections.Generic.Dictionary<string,UnityEngine.Material>();
foreach(var item in palette){string name="Cable_"+item.name,path=dir+"/Materials/"+name+".mat";var m=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(path);if(!m){m=new UnityEngine.Material(UnityEngine.Shader.Find("Universal Render Pipeline/Lit"));UnityEditor.AssetDatabase.CreateAsset(m,path);}var color=new UnityEngine.Color32(item.r,item.g,item.b,255);m.SetColor("_BaseColor",color);m.SetFloat("_Metallic",item.metal);m.SetFloat("_Smoothness",1-item.rough);if(item.glow>0){m.globalIlluminationFlags=UnityEngine.MaterialGlobalIlluminationFlags.BakedEmissive;m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",(UnityEngine.Color)color*item.glow);}UnityEditor.EditorUtility.SetDirty(m);materials.Add(name,m);}
UnityEditor.AssetDatabase.SaveAssets();var report=new System.Collections.Generic.List<string>();
foreach(var name in new[]{"PowerPlug","PowerSocket","CableStrainRelief"}){
 string path=dir+"/MM_"+name+".fbx";var importer=(UnityEditor.ModelImporter)UnityEditor.AssetImporter.GetAtPath(path);importer.importAnimation=false;importer.bakeAxisConversion=true;importer.materialImportMode=UnityEditor.ModelImporterMaterialImportMode.ImportStandard;foreach(var m in materials)importer.AddRemap(new UnityEditor.AssetImporter.SourceAssetIdentifier(typeof(UnityEngine.Material),m.Key),m.Value);importer.SaveAndReimport();
 var asset=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(path);var instance=(UnityEngine.GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(asset);
 try{instance.name=name;var rs=instance.GetComponentsInChildren<UnityEngine.Renderer>();if(rs.Any(r=>r.sharedMaterials.Any(m=>!m||m.shader.name!="Universal Render Pipeline/Lit")))throw new System.Exception("Bad materials: "+name);if(!UnityEditor.PrefabUtility.SaveAsPrefabAsset(instance,"Assets/MissionMoon/Prefabs/Power/"+name+".prefab"))throw new System.Exception("Prefab save failed");report.Add(name+": "+rs.Length+" meshes");}finally{UnityEngine.Object.DestroyImmediate(instance);}
}
foreach(var path in new[]{"Assets/MissionMoon/Models/ChargingStation/MM_ChargingStation.fbx","Assets/MissionMoon/Models/ResourceKit/MM_IronIngot.fbx"})UnityEditor.AssetDatabase.ImportAsset(path,UnityEditor.ImportAssetOptions.ForceUpdate);
return string.Join("; ",report);
