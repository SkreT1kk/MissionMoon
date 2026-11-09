using UnityEngine;

namespace MissionMoon
{
    // The array tilts on a mast; its cable socket stays on the stationary base.
    public sealed class SolarPanelTracker : MonoBehaviour
    {
        Transform pivot;
        Vector3 localNormal;
        Quaternion rest;
        Material alloy, dark, orange;

        void Start()
        {
            Transform model = null;
            foreach (Transform child in transform)
                if (!child.GetComponent<PowerPort>() && child.GetComponentInChildren<MeshFilter>())
                { model = child; break; }
            if (!model) return;
            var meshes = model.GetComponentsInChildren<MeshFilter>();
            MeshFilter cell = null;
            foreach (var mesh in meshes)
                if (mesh.name.StartsWith("Solar cell")) { cell = mesh; break; }
            if (!cell) return;
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            var size = cell.sharedMesh.bounds.size;
            Vector3 normal = size.x < size.y && size.x < size.z ? Vector3.right :
                size.y < size.z ? Vector3.up : Vector3.forward;
            normal = cell.transform.TransformDirection(normal).normalized;
            if (normal.y < 0) normal = -normal;
            Vector3 foot = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            float height = Mathf.Max(.65f, bounds.extents.magnitude + .15f);
            pivot = new GameObject("Sun tracking hinge").transform;
            pivot.SetParent(transform, true);
            pivot.position = foot + Vector3.up * height;
            model.position += pivot.position - bounds.center;
            model.SetParent(pivot, true);
            localNormal = pivot.InverseTransformDirection(normal);
            rest = pivot.rotation;
            alloy = MakeMaterial(new Color(.42f, .48f, .52f), .65f);
            dark = MakeMaterial(new Color(.035f, .05f, .065f), .2f);
            orange = MakeMaterial(new Color(.85f, .27f, .055f), .3f);
            var baseLocal = transform.InverseTransformPoint(foot);
            Part("Tracker foot", transform, baseLocal + Vector3.up * .04f, new Vector3(.55f, .08f, .48f), alloy);
            Part("Tracker mast", transform, baseLocal + Vector3.up * (height * .5f), new Vector3(.12f, height, .12f), alloy);
            foreach (var port in GetComponentsInChildren<PowerPort>(true))
            {
                foreach (Transform child in port.transform) child.gameObject.SetActive(false);
                port.transform.localPosition = baseLocal + new Vector3(0, .26f, -.14f);
                port.transform.localRotation = Quaternion.identity;
                Part("Socket housing", port.transform, Vector3.zero, new Vector3(.25f, .22f, .16f), alloy);
                Part("Socket safety rim", port.transform, new Vector3(0, 0, -.086f), new Vector3(.19f, .16f, .025f), orange);
                Part("Recessed cable socket", port.transform, new Vector3(0, 0, -.102f), new Vector3(.125f, .10f, .016f), dark);
                for (int i = -1; i <= 1; i += 2)
                    Part("Socket contact", port.transform, new Vector3(i * .03f, 0, -.114f), new Vector3(.012f, .04f, .009f), alloy);
                port.anchor = new GameObject("Cable connection").transform;
                port.anchor.SetParent(port.transform, false);
                port.anchor.localPosition = new Vector3(0, 0, -.125f);
                port.outward = new GameObject("Cable outward").transform;
                port.outward.SetParent(port.transform, false);
                port.outward.localPosition = new Vector3(0, 0, -.3f);
                var trigger = port.gameObject.AddComponent<SphereCollider>();
                trigger.isTrigger = true; trigger.radius = .18f;
            }
        }

        void Update()
        {
            if (!pivot) return;
            var cycle = LunarDayNight.Instance;
            Quaternion target = rest;
            if (cycle && cycle.SunDirection.y > .02f)
                target = Quaternion.FromToRotation(rest * localNormal, cycle.SunDirection) * rest;
            pivot.rotation = Quaternion.RotateTowards(pivot.rotation, target, 12f * Time.deltaTime);
        }

        static Material MakeMaterial(Color color, float metallic)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.color = color; material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", .4f);
            return material;
        }

        static void Part(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name; go.transform.SetParent(parent, false);
            go.transform.localPosition = position; go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
        }

        void OnDestroy()
        {
            if (alloy) Destroy(alloy);
            if (dark) Destroy(dark);
            if (orange) Destroy(orange);
        }
    }
}
