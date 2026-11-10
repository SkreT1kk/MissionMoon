using UnityEngine;
using UnityEngine.Rendering;

namespace MissionMoon
{
    [DefaultExecutionOrder(-100)]
    public sealed class LunarDayNight : MonoBehaviour
    {
        public static LunarDayNight Instance { get; private set; }
        public Light sun;
        public Transform earth;
        public Camera observer;
        [Min(30)] public float cycleSeconds = 720;
        [Range(0, 1)] public float phase = .15f;
        public float SunVisibility { get; private set; } = 1;
        [Header("Surface lighting")]
        public bool useArtDirectedAmbient;
        public Color daySky = new Color(.25f, .30f, .39f);
        public Color dayEquator = new Color(.13f, .17f, .24f);
        public Color dayGround = new Color(.055f, .065f, .085f);
        public Color eclipseSky = new Color(.14f, .17f, .23f);
        public Color eclipseEquator = new Color(.08f, .095f, .13f);
        public Color eclipseGround = new Color(.04f, .047f, .06f);
        public Vector3 SunDirection => sun ? -sun.transform.forward : Vector3.up;
        MoonCrashDirector director;
        Mesh diskMesh;
        Material diskMaterial;
        Transform disk;
        float daylightIntensity;
        Color ambientDay;

        void Awake()
        {
            Instance = this;
            director = FindAnyObjectByType<MoonCrashDirector>();
            daylightIntensity = sun.intensity;
            ambientDay = RenderSettings.ambientLight;
            CreateDisk();
            Evaluate();
            var storm = GetComponent<LunarDustStorm>();
            if (!storm) storm = gameObject.AddComponent<LunarDustStorm>();
            storm.Initialize(this, director);
        }

        void Update()
        {
            if (director && director.InControl)
                phase = Mathf.Repeat(phase + Time.deltaTime / Mathf.Max(30, cycleSeconds), 1);
            Evaluate();
        }

        public void Evaluate()
        {
            if (!sun || !earth || !observer) return;
            Vector3 toEarth = earth.position - observer.transform.position;
            float earthDistance = Mathf.Max(1, toEarth.magnitude);
            Vector3 earthDirection = toEarth / earthDistance;
            Vector3 across = Vector3.Cross(Vector3.up, earthDirection).normalized;
            Vector3 above = Vector3.Cross(earthDirection, across).normalized;
            // Slow the apparent solar motion near Earth so the eclipse is playable.
            float orbit = phase < .6f
                ? Mathf.Lerp(.1f, Mathf.PI * 2 - .1f, phase / .6f)
                : Mathf.Lerp(Mathf.PI * 2 - .1f, Mathf.PI * 2 + .1f, (phase - .6f) / .4f);
            Vector3 direction = (earthDirection + across * (Mathf.Sin(orbit) * .8f) +
                above * ((1 - Mathf.Cos(orbit)) * .2f)).normalized;
            sun.transform.rotation = Quaternion.LookRotation(-direction, above);
            float radius = earth.GetComponent<Renderer>().bounds.extents.magnitude / Mathf.Sqrt(3);
            float earthAngle = Mathf.Asin(Mathf.Clamp01(radius / earthDistance));
            const float sunAngle = .009f;
            float separation = Vector3.Angle(direction, earthDirection) * Mathf.Deg2Rad;
            SunVisibility = Mathf.SmoothStep(0, 1,
                Mathf.InverseLerp(Mathf.Max(0, earthAngle - sunAngle), earthAngle + sunAngle, separation));
            sun.intensity = daylightIntensity * SunVisibility;
            if (useArtDirectedAmbient)
            {
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = Color.Lerp(eclipseSky, daySky, SunVisibility);
                RenderSettings.ambientEquatorColor = Color.Lerp(eclipseEquator, dayEquator, SunVisibility);
                RenderSettings.ambientGroundColor = Color.Lerp(eclipseGround, dayGround, SunVisibility);
            }
            else RenderSettings.ambientLight = Color.Lerp(new Color(.025f,.035f,.065f), ambientDay, SunVisibility);
            if (disk)
            {
                float distance = earthDistance + radius + 100;
                disk.position = observer.transform.position + direction * distance;
                disk.rotation = Quaternion.LookRotation(-direction, above);
                disk.localScale = Vector3.one * (Mathf.Tan(sunAngle) * distance);
            }
        }

        void CreateDisk()
        {
            var root = new GameObject("Sun • visible disk");
            root.transform.SetParent(transform, false);
            disk = root.transform;
            const int segments = 64;
            var points = new Vector3[segments + 1];
            var indices = new int[segments * 3];
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2 / segments;
                points[i + 1] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
                indices[i * 3] = 0;
                indices[i * 3 + 1] = i + 1;
                indices[i * 3 + 2] = (i + 1) % segments + 1;
            }
            diskMesh = new Mesh { name = "Solar disk" };
            diskMesh.vertices = points;
            diskMesh.triangles = indices;
            diskMesh.RecalculateBounds();
            root.AddComponent<MeshFilter>().sharedMesh = diskMesh;
            diskMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            diskMaterial.SetColor("_BaseColor", new Color(8, 6, 3));
            diskMaterial.SetFloat("_Cull", 0);
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = diskMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (diskMesh) Destroy(diskMesh);
            if (diskMaterial) Destroy(diskMaterial);
        }
    }
}
