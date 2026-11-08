using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MissionMoon.Editor
{
    public static class AirFilterMissionBuilder
    {
        const string Folder = "Assets/MissionMoon/Generated/";
        const float Left = 5, Right = 25, South = -10, North = 10, Step = .25f;
        const float FilterX = 20.4f;

        [MenuItem("Mission Moon/Install air filter mission")]
        public static void Install()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play Mode before installing the mission.");
            var director = UnityEngine.Object.FindAnyObjectByType<MoonCrashDirector>();
            if (!director) throw new InvalidOperationException("Open the MoonCrash intro scene.");
            if (director.airFilterMission) return;
            var ground = GameObject.Find("Moon • crater field");
            var source = AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"LunarTerrain.asset");
            if (!ground || !source || source.vertexCount != 181*181)
                throw new InvalidOperationException("The original lunar terrain grid is required.");
            var terrain = CreateCrater(source);
            var filter = ground.GetComponent<MeshFilter>();
            var collider = ground.GetComponent<MeshCollider>();
            Undo.RecordObjects(new UnityEngine.Object[]{filter,collider,director},"Install air filter mission");
            filter.sharedMesh = terrain;
            collider.sharedMesh = terrain;

            var ivory = Material("Air Filter Ivory",new Color(.88f,.86f,.72f));
            var teal = Material("Air Filter Teal",new Color(.03f,.26f,.28f));
            var beacon = Material("Air Filter Beacon",new Color(1,.56f,.08f),true);
            var dark = Material("Air Filter Socket",new Color(.045f,.07f,.09f));

            var root = new GameObject("Mission • recover air filter");
            Undo.RegisterCreatedObjectUndo(root,"Create air filter mission");
            var mission = root.AddComponent<AirFilterMission>();
            var pickup = new GameObject("Spare air filter");
            pickup.transform.SetParent(root.transform,false);
            pickup.transform.position = new Vector3(FilterX,Height(source.vertices,FilterX,0)+.38f,0);
            Cartridge(pickup.transform,ivory,teal,beacon);
            var mast = Part("Locator mast",PrimitiveType.Cube,pickup.transform,new Vector3(0,.42f,0),new Vector3(.055f,.73f,.055f),teal);
            Part("Locator light",PrimitiveType.Sphere,pickup.transform,new Vector3(0,.82f,0),Vector3.one*.22f,beacon);
            var light = mast.gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1,.54f,.10f);
            light.range = 3.2f;
            light.intensity = 2;
            mission.recoveryFilter = pickup;

            var socket = new GameObject("Cabin air filter socket");
            socket.transform.SetParent(director.visual,false);
            socket.transform.localPosition = new Vector3(-1.20f,2.63f,.65f);
            Undo.RegisterCreatedObjectUndo(socket,"Create cabin filter socket");
            Part("Socket backplate",PrimitiveType.Cube,socket.transform,new Vector3(0,0,.13f),new Vector3(.58f,.45f,.14f),dark);
            Part("Socket left clamp",PrimitiveType.Cube,socket.transform,new Vector3(-.26f,0,.035f),new Vector3(.07f,.38f,.15f),teal);
            Part("Socket right clamp",PrimitiveType.Cube,socket.transform,new Vector3(.26f,0,.035f),new Vector3(.07f,.38f,.15f),teal);
            var installed = new GameObject("Installed air filter");
            installed.transform.SetParent(socket.transform,false);
            installed.transform.localScale = Vector3.one*.74f;
            Cartridge(installed.transform,ivory,teal,beacon);
            mission.socket = socket.transform;
            mission.installedFilter = installed;
            AddInstallZone(mission);
            AddRockTrap(mission);
            mission.ResetMission();
            director.airFilterMission = mission;
            EditorUtility.SetDirty(director);
            EditorSceneManager.MarkSceneDirty(director.gameObject.scene);
            EditorSceneManager.SaveScene(director.gameObject.scene);
            AssetDatabase.SaveAssets();
        }

        public static void AddInstallZone(AirFilterMission mission)
        {
            if (mission.installZone) return;
            var marker = new GameObject("Green air filter install zone");
            marker.transform.SetParent(mission.socket,false);
            Undo.RegisterCreatedObjectUndo(marker,"Mark the filter socket");
            var glow = new GameObject("Socket green locator").AddComponent<Light>();
            glow.transform.SetParent(marker.transform,false);
            glow.transform.localPosition = new Vector3(0,0,-.38f);
            glow.type = LightType.Point;
            glow.color = new Color(.16f,1,.29f);
            glow.intensity = 1.4f;
            glow.range = 1.8f;
            Undo.RecordObject(mission,"Assign air filter install zone");
            mission.installZone = marker;
            AddFilterGhost(mission);
            marker.SetActive(false);
            EditorUtility.SetDirty(mission);
        }

        public static void AddFilterGhost(AirFilterMission mission)
        {
            var marker = mission.installZone.transform;
            if (marker.Find("Filter placement silhouette")) return;

            for (int i = marker.childCount - 1; i >= 0; i--)
            {
                var child = marker.GetChild(i);
                if (child.name.StartsWith("Green ", StringComparison.Ordinal))
                    Undo.DestroyObjectImmediate(child.gameObject);
            }

            const string path = Folder + "Air Filter Ghost.mat";
            var green = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!green)
            {
                green = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                green.SetColor("_BaseColor", new Color(.14f, 1f, .38f, .36f));
                green.SetFloat("_Surface", 1);
                green.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                green.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                green.SetFloat("_ZWrite", 0);
                green.SetOverrideTag("RenderType", "Transparent");
                green.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                green.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                green.SetShaderPassEnabled("ShadowCaster", false);
                AssetDatabase.CreateAsset(green, path);
            }

            var ghost = UnityEngine.Object.Instantiate(mission.installedFilter, marker, false);
            ghost.name = "Filter placement silhouette";
            foreach (var renderer in ghost.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.name.StartsWith("AF01 ", StringComparison.Ordinal))
                    renderer.enabled = renderer.name == "AF01 lunar ceramic" || renderer.name == "AF01 petrol enamel";
                renderer.sharedMaterial = green;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            ghost.SetActive(true);
            Undo.RegisterCreatedObjectUndo(ghost, "Add filter placement silhouette");
        }

        public static void AddRockTrap(AirFilterMission mission)
        {
            if (mission.jammedPoint) return;
            var filter = mission.recoveryFilter.transform;
            var ground = GameObject.Find("Moon • crater field").GetComponent<MeshCollider>();
            float GroundAt(float x,float z)
            {
                if (!ground.Raycast(new Ray(new Vector3(x,15,z),Vector3.down),out var hit,30))
                    throw new InvalidOperationException("No terrain under the filter trap.");
                return hit.point.y;
            }
            var basePosition = filter.position;
            var root = new GameObject("Rocks • jammed air filter");
            root.transform.SetParent(mission.transform,false);
            Undo.RegisterCreatedObjectUndo(root,"Build filter rock trap");
            var basalt = Material("Air Filter Trap Basalt",new Color(.20f,.19f,.18f));
            foreach (int side in new[]{-1,1})
            {
                float x = basePosition.x+.24f;
                float z = basePosition.z+side*.51f;
                var stone = Part("Wedging stone",PrimitiveType.Sphere,root.transform,
                    new Vector3(x,GroundAt(x,z)+.41f,z),new Vector3(.84f,.94f,.65f),basalt);
                stone.localRotation = Quaternion.Euler(side*12,side*14,side*9);
                var collision = stone.gameObject.AddComponent<MeshCollider>();
                collision.sharedMesh = stone.GetComponent<MeshFilter>().sharedMesh;
                LunarRockBuilder.ApplyQuestVisual(stone.gameObject);
            }
            var jammed = new GameObject("Filter trapped pose").transform;
            jammed.SetParent(root.transform,false);
            jammed.SetPositionAndRotation(new Vector3(basePosition.x,GroundAt(basePosition.x,basePosition.z)+.62f,basePosition.z),
                Quaternion.Euler(0,90,0));
            var landing = new GameObject("Filter released pose").transform;
            landing.SetParent(root.transform,false);
            float landingX = basePosition.x+1.30f;
            landing.SetPositionAndRotation(new Vector3(landingX,GroundAt(landingX,basePosition.z)+.235f,basePosition.z),
                Quaternion.Euler(7,95,8));
            Undo.RecordObject(mission,"Connect filter trap");
            Undo.RecordObject(filter,"Position trapped filter");
            var target = Undo.AddComponent<BoxCollider>(filter.gameObject);
            target.center = new Vector3(0,.12f,-.035f);
            target.size = new Vector3(.72f,.82f,.68f);
            target.isTrigger = true;
            mission.jammedPoint = jammed;
            mission.landingPoint = landing;
            mission.jetTarget = target;
            mission.ResetMission();
            EditorUtility.SetDirty(mission);
        }

        static void Cartridge(Transform parent, Material ivory, Material teal, Material beacon)
        {
            var cartridge = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Modules/AirFilter/AF-01 Cartridge.prefab");
            if (cartridge)
            {
                PrefabUtility.InstantiatePrefab(cartridge, parent);
                return;
            }

            Part("Filter housing",PrimitiveType.Cube,parent,Vector3.zero,new Vector3(.54f,.39f,.34f),ivory);
            Part("Filter grille",PrimitiveType.Cube,parent,new Vector3(0,0,-.177f),new Vector3(.41f,.27f,.02f),teal);
            for (int i = -2; i <= 2; i++)
                Part("Intake fin",PrimitiveType.Cube,parent,new Vector3(i*.069f,0,-.192f),new Vector3(.025f,.21f,.024f),ivory);
            Part("Service indicator",PrimitiveType.Sphere,parent,new Vector3(0,.20f,0),Vector3.one*.10f,beacon);
        }

        static Transform Part(string name, PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent,false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = material;
            UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
            return part.transform;
        }

        static Material Material(string name, Color color, bool emissive = false)
        {
            string path = Folder+name+".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            material.SetColor("_BaseColor",color);
            if (emissive)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor",color*2);
            }
            AssetDatabase.CreateAsset(material,path);
            return material;
        }

        static Mesh CreateCrater(Mesh source)
        {
            var baseVertices = source.vertices;
            var vertices = new List<Vector3>(baseVertices);
            var uv = new List<Vector2>(source.uv);
            var triangles = new List<int>();
            var original = source.triangles;
            for (int i = 0; i < original.Length; i += 3)
            {
                var center = (baseVertices[original[i]]+baseVertices[original[i+1]]+baseVertices[original[i+2]])/3;
                if (center.x > Left && center.x < Right && center.z > South && center.z < North) continue;
                triangles.Add(original[i]); triangles.Add(original[i+1]); triangles.Add(original[i+2]);
            }
            int count = Mathf.RoundToInt((Right-Left)/Step)+1;
            int offset = vertices.Count;
            for (int z = 0; z < count; z++)
            for (int x = 0; x < count; x++)
            {
                float px = Left+x*Step, pz = South+z*Step;
                vertices.Add(new Vector3(px,Height(baseVertices,px,pz),pz));
                uv.Add(new Vector2(px*.04f,pz*.04f));
                if (x == count-1 || z == count-1) continue;
                int i = offset+z*count+x;
                triangles.Add(i); triangles.Add(i+count); triangles.Add(i+1);
                triangles.Add(i+1); triangles.Add(i+count); triangles.Add(i+count+1);
            }
            const string path = Folder+"FilterCraterTerrain.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = !mesh;
            if (isNew) mesh = new Mesh { name = "Lunar terrain with filter crater" };
            mesh.Clear();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (isNew) AssetDatabase.CreateAsset(mesh,path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static float Height(Vector3[] vertices,float x,float z)
        {
            float gx=(x+450)/5, gz=(z+450)/5;
            int ix=Mathf.FloorToInt(gx), iz=Mathf.FloorToInt(gz);
            float u=gx-ix, v=gz-iz;
            int i=iz*181+ix;
            float a=vertices[i].y, b=vertices[i+1].y, c=vertices[i+181].y, d=vertices[i+182].y;
            float baseHeight=u+v<=1 ? a+(b-a)*u+(c-a)*v : d+(c-d)*(1-u)+(b-d)*(1-v);
            float distance = new Vector2((x-14.5f)/4.35f,z/6.6f).magnitude;
            float depth = 2.0f*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.42f,1,distance)));
            return baseHeight-depth;
        }
    }
}
