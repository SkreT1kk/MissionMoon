using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using TMPro;

namespace MissionMoon.Editor
{
    public static class MoonCrashBuilder
    {
        const string Root = "Assets/MissionMoon";
        static Material lunar, rock, glow, particle;
        static TMP_FontAsset font;
        [MenuItem("Mission Moon/Build crash intro")]
        public static void Build()
        {
            Directory.CreateDirectory(Root+"/Generated"); Directory.CreateDirectory(Root+"/Scenes");
            var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (active.isDirty && !string.IsNullOrEmpty(active.path)) EditorSceneManager.SaveScene(active);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = null; RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.19f,.22f,.30f); RenderSettings.fog = false;
            lunar = Mat("Lunar basalt",new Color(.35f,.36f,.39f),.95f);
            rock = Mat("Moon rock",new Color(.22f,.24f,.27f),.95f);
            glow = Mat("Warm emissive",new Color(1,.33f,.06f),.4f,true);
            particle = ParticleMaterial();
            CreateGround(); CreateRocks(); CreateStars(); CreateEarth();
            var sun = new GameObject("Sun • low lunar sunlight").AddComponent<Light>();
            sun.type=LightType.Directional;sun.intensity=2.7f;sun.color=new Color(1,.90f,.76f);sun.shadows=LightShadows.Soft;
            sun.transform.rotation=Quaternion.Euler(23,-45,0);sun.shadowBias=.025f;sun.shadowNormalBias=.12f;
            var rim = new GameObject("Earthshine").AddComponent<Light>();rim.type=LightType.Directional;rim.intensity=.22f;rim.color=new Color(.40f,.57f,1);rim.transform.rotation=Quaternion.Euler(40,130,0);
            var director = new GameObject("Mission Moon • Crash Director").AddComponent<MoonCrashDirector>();
            var ship = new GameObject("Lunar Habitat • flight root");director.ship=ship.transform;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Models/LunarHabitat.fbx");
            if (!model) throw new Exception("LunarHabitat.fbx has not imported yet.");
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(model);
            visual.name="Lunar Habitat • model";visual.transform.SetParent(ship.transform,false);visual.transform.localRotation=Quaternion.Euler(0,90,0);director.visual=visual.transform;
            RemapMaterials(visual);
            director.cockpit=Find(visual,"MM_CockpitCamera");director.cockpitLook=Find(visual,"MM_CockpitLook");
            director.spawn=Find(visual,"MM_PlayerSpawn");director.exitPoint=Find(visual,"MM_ExitPoint");
            director.hatchClip=AssetDatabase.LoadAllAssetsAtPath(Root+"/Models/LunarHabitat.fbx").OfType<AnimationClip>().FirstOrDefault(c=>!c.name.StartsWith("__"));
            if (!director.hatchClip) throw new Exception("FBX hatch animation was not imported.");
            if (visual.TryGetComponent<Animation>(out var automatic)) automatic.enabled=false;
            foreach (var mf in visual.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh==null || mf.name.Contains("fastener") || mf.name.Contains("light") || mf.name.Contains("reflection")) continue;
                var mc=mf.gameObject.AddComponent<MeshCollider>();mc.sharedMesh=mf.sharedMesh;
            }
            var camera = new GameObject("Main Camera").AddComponent<Camera>();camera.tag="MainCamera";camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.002f,.004f,.012f);camera.nearClipPlane=.045f;camera.farClipPlane=2200;
            camera.gameObject.AddComponent<AudioListener>();camera.allowHDR=true;var data=camera.GetUniversalAdditionalCameraData();data.renderPostProcessing=true;data.volumeLayerMask=1;
            director.view=camera;
            var player=new GameObject("Player • first person").AddComponent<CharacterController>();player.height=1.75f;player.radius=.22f;player.center=new Vector3(0,.875f,0);player.stepOffset=.32f;player.slopeLimit=55;player.skinWidth=.025f;player.enabled=false;director.player=player;
            var playerRig=player.gameObject.AddComponent<FirstPersonPlayer>();
            playerRig.eye=new GameObject("CameraPivot - eye height").transform;playerRig.eye.SetParent(player.transform,false);playerRig.eye.localPosition=Vector3.up*1.53f;
            director.warningLight=PointLight("Cabin • warning beacon",new Color(1,.05f,.015f),5,7,visual.transform,director.cockpit.localPosition+Vector3.up*.3f);
            // Marker positions are read in world space, avoiding assumptions about FBX axis nodes.
            director.warningLight.transform.position=director.cockpit.position+Vector3.up*.35f;
            foreach(var x in new[]{-1.6f,0f,1.6f}) PointLight("Cabin • warm fill",new Color(1,.75f,.45f),1.3f,4,visual.transform,new Vector3(x,3.8f,0));
            director.engineLight=PointLight("Engine • thrust light",new Color(.20f,.55f,1),10,14,visual.transform,new Vector3(-.8f,.6f,0));
            director.thruster=Particles("Engine • intermittent exhaust",visual.transform,new Vector3(-.8f,.7f,0),new Color(.16f,.5f,1,.75f),.16f,1.2f,45,5,false);
            director.thruster.transform.localRotation=Quaternion.Euler(90,0,0);
            director.dust=Particles("Impact • ballistic regolith",null,new Vector3(0,.1f,14),new Color(.52f,.49f,.44f,.5f),.5f,2.8f,0,5,true);
            director.engineAudio=Audio("Engine rumble",ship.transform,Root+"/Audio/engine.wav",true,.25f);
            director.alarmAudio=Audio("Cabin alarm",camera.transform,Root+"/Audio/alarm.wav",true,.20f);
            director.impactAudio=Audio("Landing impact",ship.transform,Root+"/Audio/impact.wav",false,.75f);
            CreateUI(director); CreateVolume();
            ship.transform.position=new Vector3(0,-.15f,0);ship.transform.rotation=Quaternion.Euler(0,180,0);
            director.hatchClip.SampleAnimation(visual,104f/25f);
            camera.transform.position=ship.transform.position+new Vector3(19,9,-22);camera.transform.LookAt(ship.transform.position+Vector3.up*2.7f);camera.fieldOfView=50;
            var path=Root+"/Scenes/MoonCrash_Intro.unity";
            EditorSceneManager.SaveScene(scene,path);AssetDatabase.SaveAssets();
            ShipCrashModelBuilder.Build();
            EditorBuildSettings.scenes = new[]{new EditorBuildSettingsScene(path,true)}.Concat(EditorBuildSettings.scenes.Where(s=>s.path!=path)).ToArray();
            Selection.activeGameObject=director.gameObject;
            if(SceneView.lastActiveSceneView) SceneView.lastActiveSceneView.LookAt(new Vector3(0,2,0),Quaternion.Euler(18,-35,0),22);
            Debug.Log("[Mission Moon] Crash intro built. Press Play. Space skips, F opens hatch, R replays.");
        }
        public static string PrepareModel()
        {
            var path=Root+"/Models/LunarHabitat.fbx";AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(ModelImporter)AssetImporter.GetAtPath(path);importer.importAnimation=true;importer.animationType=ModelImporterAnimationType.Legacy;importer.bakeAxisConversion=true;importer.useFileScale=true;importer.isReadable=true;importer.SaveAndReimport();
            return string.Join("; ",AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Select(c=>c.name+" "+c.length+"s"));
        }
        static Transform Find(GameObject root,string name)
        { var t=root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x=>x.name==name);if(!t)throw new Exception("Missing marker "+name);return t; }
        static Material Mat(string name,Color color,float rough=.6f,bool emission=false)
        {
            string p=Root+"/Generated/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(p);
            if(!m){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,p);}
            m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",1-rough);
            if(emission){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",color*2);}
            return m;
        }
        static void RemapMaterials(GameObject model)
        {
            foreach(var r in model.GetComponentsInChildren<Renderer>())
            {
                var materials=r.sharedMaterials;
                for(int i=0;i<materials.Length;i++)
                {
                    string n=materials[i]?materials[i].name:"";Color c=new Color(.84f,.79f,.65f);float rough=.45f;bool emit=false;
                    if(n.StartsWith("02"))c=new Color(.95f,.90f,.77f);
                    if(n.StartsWith("03"))c=new Color(1,.20f,.025f);
                    if(n.StartsWith("04"))c=new Color(.035f,.19f,.23f);
                    if(n.StartsWith("05"))c=new Color(.025f,.04f,.045f);
                    if(n.StartsWith("07"))c=new Color(.035f,.24f,.28f);
                    if(n.StartsWith("08"))c=new Color(.23f,.29f,.29f);
                    if(n.StartsWith("09")){c=new Color(1,.58f,.22f);emit=true;}
                    if(n.StartsWith("10")){c=new Color(.035f,.5f,.64f);emit=true;}
                    if(n.StartsWith("11"))c=new Color(.25f,.31f,.30f);
                    string safe=string.Concat(n.Select(ch=>char.IsLetterOrDigit(ch)||ch==' '||ch=='_'?ch:'_'));
                    var m=Mat("Ship "+safe,c,rough,emit);
                    if(n.StartsWith("06"))
                    {
                        m.SetFloat("_Surface",1);m.SetFloat("_Blend",0);m.SetFloat("_SrcBlend",(int)BlendMode.SrcAlpha);m.SetFloat("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);m.SetFloat("_ZWrite",0);m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");m.renderQueue=3000;m.SetColor("_BaseColor",new Color(.28f,.58f,.68f,.10f));m.SetFloat("_Smoothness",.9f);
                    }
                    materials[i]=m;
                }
                r.sharedMaterials=materials;
            }
        }
        static float Height(float x,float z)
        {
            float r=Mathf.Sqrt(x*x+z*z);float fade=Mathf.SmoothStep(0,1,Mathf.InverseLerp(22,65,r));
            float h=(Mathf.PerlinNoise(x*.009f+20,z*.009f+40)-.5f)*17+(Mathf.PerlinNoise(x*.04f+9,z*.04f+8)-.5f)*2;
            foreach(var c in new[]{new Vector3(-65,0,-80),new Vector3(100,0,65),new Vector3(-140,0,90),new Vector3(45,0,-130)})
            {float d=Vector2.Distance(new Vector2(x,z),new Vector2(c.x,c.z));h+=Mathf.Exp(-Mathf.Pow((d-24)/5,2))*4-Mathf.Exp(-d*d/290)*5;}
            return h*fade;
        }
        static void CreateGround()
        {
            int n=181;float size=900;var v=new Vector3[n*n];var uv=new Vector2[v.Length];var colors=new Color[v.Length];var tris=new int[(n-1)*(n-1)*6];int k=0;
            for(int z=0;z<n;z++)for(int x=0;x<n;x++){int i=z*n+x;float px=(x/(float)(n-1)-.5f)*size,pz=(z/(float)(n-1)-.5f)*size;v[i]=new Vector3(px,Height(px,pz),pz);uv[i]=new Vector2(px*.04f,pz*.04f);colors[i]=Color.white;}
            for(int z=0;z<n-1;z++)for(int x=0;x<n-1;x++){int i=z*n+x;tris[k++]=i;tris[k++]=i+n;tris[k++]=i+1;tris[k++]=i+1;tris[k++]=i+n;tris[k++]=i+n+1;}
            var mesh=new Mesh{name="Lunar crater field",indexFormat=IndexFormat.UInt32};mesh.vertices=v;mesh.uv=uv;mesh.colors=colors;mesh.triangles=tris;mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,Root+"/Generated/LunarTerrain.asset");
            var g=new GameObject("Moon • crater field");g.AddComponent<MeshFilter>().sharedMesh=mesh;g.AddComponent<MeshRenderer>().sharedMaterial=lunar;g.AddComponent<MeshCollider>().sharedMesh=mesh;
        }
        static void CreateRocks()
        {
            var root=new GameObject("Moon • scattered rocks");UnityEngine.Random.InitState(831);
            for(int i=0;i<180;i++)
            {
                float x=UnityEngine.Random.Range(-190f,190),z=UnityEngine.Random.Range(-190f,190);if(new Vector2(x,z).magnitude<20)continue;
                var go=GameObject.CreatePrimitive(PrimitiveType.Sphere);go.name="Basalt "+i;go.transform.SetParent(root.transform);float s=UnityEngine.Random.Range(.3f,2.8f);go.transform.position=new Vector3(x,Height(x,z)+s*.25f,z);go.transform.localScale=new Vector3(s,s*UnityEngine.Random.Range(.5f,1),s*.8f);go.transform.rotation=UnityEngine.Random.rotation;go.GetComponent<Renderer>().sharedMaterial=rock;
            }
        }
        static void CreateStars()
        {
            var parent=new GameObject("Sky • fixed stars");var verts=new Vector3[900*4];var triangles=new int[900*6];UnityEngine.Random.InitState(732);
            for(int i=0;i<900;i++)
            {
                Vector3 p=UnityEngine.Random.onUnitSphere*1300;if(p.y<0)p.y=-p.y;Vector3 right=Vector3.Cross(p.normalized,Vector3.up).normalized;Vector3 up=Vector3.Cross(right,p.normalized).normalized;float size=UnityEngine.Random.Range(.18f,.65f);
                verts[i*4]=p-right*size-up*size;verts[i*4+1]=p+right*size-up*size;verts[i*4+2]=p+right*size+up*size;verts[i*4+3]=p-right*size+up*size;
                for(int j=0;j<6;j++)triangles[i*6+j]=i*4+new[]{0,2,1,0,3,2}[j];
            }
            var mesh=new Mesh{name="Star points"};mesh.vertices=verts;mesh.triangles=triangles;mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,Root+"/Generated/Stars.asset");parent.AddComponent<MeshFilter>().sharedMesh=mesh;
            var m=new Material(Shader.Find("Universal Render Pipeline/Unlit"));m.SetColor("_BaseColor",new Color(.65f,.72f,.82f));m.SetFloat("_Cull",0);AssetDatabase.CreateAsset(m,Root+"/Generated/Stars.mat");parent.AddComponent<MeshRenderer>().sharedMaterial=m;
        }
        static void CreateEarth()
        {
            var tex=new Texture2D(256,128,TextureFormat.RGB24,false);for(int y=0;y<128;y++)for(int x=0;x<256;x++)
            {float n=Mathf.PerlinNoise(x*.035f+7,y*.05f+3);float cloud=Mathf.PerlinNoise(x*.08f,y*.11f);var c=n>.53f?new Color(.14f,.32f,.25f):new Color(.025f,.17f,.38f);if(cloud>.57)c=Color.Lerp(c,new Color(.85f,.91f,1),(cloud-.57f)*3);tex.SetPixel(x,y,c);}tex.Apply();
            File.WriteAllBytes(Root+"/Generated/Earth.png",tex.EncodeToPNG());AssetDatabase.ImportAsset(Root+"/Generated/Earth.png");
            var earth=GameObject.CreatePrimitive(PrimitiveType.Sphere);earth.name="Sky • Earth";earth.transform.position=new Vector3(100,175,-650);earth.transform.localScale=Vector3.one*45;UnityEngine.Object.DestroyImmediate(earth.GetComponent<Collider>());
            var m=Mat("Earth",Color.white,.8f);m.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/Generated/Earth.png"));earth.GetComponent<Renderer>().sharedMaterial=m;
        }
        static Material ParticleMaterial()
        {
            var tex=new Texture2D(64,64,TextureFormat.RGBA32,false);for(int y=0;y<64;y++)for(int x=0;x<64;x++){float d=Vector2.Distance(new Vector2(x,y),new Vector2(31.5f,31.5f))/32;tex.SetPixel(x,y,new Color(1,1,1,Mathf.Pow(Mathf.Clamp01(1-d),1.5f)));}tex.Apply();File.WriteAllBytes(Root+"/Generated/Puff.png",tex.EncodeToPNG());AssetDatabase.ImportAsset(Root+"/Generated/Puff.png");
            var m=new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));m.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/Generated/Puff.png"));m.SetFloat("_Surface",1);m.SetFloat("_Blend",0);m.SetFloat("_ZWrite",0);m.SetFloat("_SrcBlend",(int)BlendMode.SrcAlpha);m.SetFloat("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");m.renderQueue=3000;AssetDatabase.CreateAsset(m,Root+"/Generated/Dust.mat");return m;
        }
        static ParticleSystem Particles(string name,Transform parent,Vector3 position,Color color,float minSize,float maxSize,float rate,float speed,bool burst)
        {
            var g=new GameObject(name);g.transform.SetParent(parent,false);g.transform.localPosition=position;var ps=g.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);var main=ps.main;main.playOnAwake=false;main.loop=!burst;main.duration=burst?3:1;main.startLifetime=burst?new ParticleSystem.MinMaxCurve(1.5f,4):new ParticleSystem.MinMaxCurve(.1f,.4f);main.startSize=new ParticleSystem.MinMaxCurve(minSize,maxSize);main.startSpeed=new ParticleSystem.MinMaxCurve(speed*.3f,speed);main.startColor=color;main.simulationSpace=ParticleSystemSimulationSpace.World;main.gravityModifier=burst?.16f:0;main.maxParticles=900;
            var em=ps.emission;em.rateOverTime=rate;if(burst)em.SetBursts(new[]{new ParticleSystem.Burst(0,250),new ParticleSystem.Burst(.25f,120),new ParticleSystem.Burst(.5f,100)});
            var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=burst?82:15;shape.radius=burst?4:.3f;var life=ps.colorOverLifetime;life.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(.8f,0),new GradientAlphaKey(0,1)});life.color=gradient;
            if(burst)g.transform.rotation=Quaternion.Euler(-90,0,0);g.GetComponent<ParticleSystemRenderer>().sharedMaterial=particle;return ps;
        }
        static Light PointLight(string name,Color color,float intensity,float range,Transform parent,Vector3 pos)
        {var g=new GameObject(name);g.transform.SetParent(parent,false);g.transform.localPosition=pos;var l=g.AddComponent<Light>();l.type=LightType.Point;l.color=color;l.intensity=intensity;l.range=range;return l;}
        static AudioSource Audio(string name,Transform parent,string path,bool loop,float volume)
        {var g=new GameObject(name);g.transform.SetParent(parent,false);var a=g.AddComponent<AudioSource>();a.clip=AssetDatabase.LoadAssetAtPath<AudioClip>(path);a.loop=loop;a.volume=volume;a.spatialBlend=0;a.playOnAwake=false;return a;}
        static void CreateUI(MoonCrashDirector d)
        {
            var source=AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Fonts/LiberationSans.ttf");if(!source)throw new Exception("Import TMP Essential Resources first.");
            font=TMP_FontAsset.CreateFontAsset(source,64,7,UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,1024,1024,AtlasPopulationMode.Dynamic,true);font.name="Mission Moon Cyrillic";
            string chars="ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 —•…/";for(char c='А';c<='я';c++)chars+=c;chars+="Ёё";font.TryAddCharacters(chars,out string missing);
            AssetDatabase.CreateAsset(font,Root+"/Generated/Cyrillic.asset");AssetDatabase.AddObjectToAsset(font.material,font);foreach(var t in font.atlasTextures)if(t)AssetDatabase.AddObjectToAsset(t,font);
            var canvas=new GameObject("HUD • mission captions",typeof(RectTransform),typeof(Canvas),typeof(UnityEngine.UI.CanvasScaler));canvas.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;var scale=canvas.GetComponent<UnityEngine.UI.CanvasScaler>();scale.uiScaleMode=UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;scale.referenceResolution=new Vector2(1920,1080);scale.matchWidthOrHeight=.5f;
            d.bars=new GameObject("Cinematic letterbox",typeof(RectTransform));d.bars.transform.SetParent(canvas.transform,false);Stretch(d.bars.GetComponent<RectTransform>());
            Panel("Top bar",d.bars.transform,new Vector2(0,1),new Vector2(1,1),new Vector2(0,100),new Vector2(0,-50),Color.black);
            Panel("Bottom bar",d.bars.transform,Vector2.zero,new Vector2(1,0),new Vector2(0,100),new Vector2(0,50),Color.black);
            d.chapter=Text("Chapter",canvas.transform,new Vector2(0,1),new Vector2(0,1),new Vector2(1100,55),new Vector2(55,-140),26,new Color(1,.65f,.3f),TextAlignmentOptions.Left);
            d.status=Text("Status",canvas.transform,new Vector2(0,1),new Vector2(0,1),new Vector2(1400,50),new Vector2(55,-190),21,new Color(.73f,.81f,.86f),TextAlignmentOptions.Left);
            d.subtitle=Text("Caption",canvas.transform,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(1500,90),new Vector2(0,170),31,Color.white,TextAlignmentOptions.Center);
            d.hint=Text("Controls",canvas.transform,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(1700,55),new Vector2(0,60),21,new Color(.72f,.8f,.85f),TextAlignmentOptions.Center);
            d.chapter.text="МИССИЯ ЛУНА";d.status.text="АВАРИЙНАЯ ПОСАДКА";d.hint.text="ПРОБЕЛ — ПРОПУСТИТЬ";
            var fade=Panel("Fade",canvas.transform,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero,Color.clear);d.fade=fade;
        }
        static void Stretch(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
        static UnityEngine.UI.Image Panel(string name,Transform parent,Vector2 min,Vector2 max,Vector2 size,Vector2 position,Color color)
        {var g=new GameObject(name,typeof(RectTransform),typeof(UnityEngine.UI.Image));g.transform.SetParent(parent,false);var r=g.GetComponent<RectTransform>();r.anchorMin=min;r.anchorMax=max;r.sizeDelta=size;r.anchoredPosition=position;var image=g.GetComponent<UnityEngine.UI.Image>();image.color=color;image.raycastTarget=false;return image;}
        static TextMeshProUGUI Text(string name,Transform parent,Vector2 min,Vector2 max,Vector2 size,Vector2 pos,int fontSize,Color color,TextAlignmentOptions alignment)
        {var g=new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI));g.transform.SetParent(parent,false);var t=g.GetComponent<TextMeshProUGUI>();t.font=font;t.fontSize=fontSize;t.color=color;t.alignment=alignment;t.raycastTarget=false;var r=t.rectTransform;r.anchorMin=min;r.anchorMax=max;r.sizeDelta=size;r.anchoredPosition=pos;if(min.x==0)r.pivot=new Vector2(0,.5f);return t;}
        static void CreateVolume()
        {
            var v=new GameObject("Look • lunar contrast").AddComponent<Volume>();v.isGlobal=true;v.priority=1;
            var profile=ScriptableObject.CreateInstance<VolumeProfile>();var bloom=profile.Add<Bloom>(true);bloom.intensity.Override(.18f);bloom.threshold.Override(1.1f);bloom.scatter.Override(.55f);
            var tone=profile.Add<Tonemapping>(true);tone.mode.Override(TonemappingMode.ACES);var vignette=profile.Add<Vignette>(true);vignette.intensity.Override(.22f);vignette.smoothness.Override(.5f);
            AssetDatabase.CreateAsset(profile,Root+"/Generated/LunarLook.asset");foreach(var c in profile.components)AssetDatabase.AddObjectToAsset(c,profile);v.sharedProfile=profile;
        }
    }
}
