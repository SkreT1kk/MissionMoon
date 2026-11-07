using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MissionMoon
{
    public sealed class PowerCable : MonoBehaviour
    {
        public PowerPort Output { get; private set; }
        public PowerPort Input { get; private set; }
        public float Length { get; private set; }
        public bool PathClear { get; private set; }
        public IReadOnlyList<Vector3> Route => route;
        LunarPowerNetwork network;
        Mesh mesh;
        MeshRenderer tube;
        Transform plugA, plugB, exitA, exitB;
        Vector3 matingOffset;
        readonly List<Vector3> route = new();
        MaterialPropertyBlock properties;
        Vector3 lastA, lastB;
        bool completed;

        internal void Initialize(LunarPowerNetwork owner)
        {
            network = owner;
            mesh = new Mesh { name = "Procedural power cable" };
            mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            tube = gameObject.AddComponent<MeshRenderer>();
            tube.sharedMaterial = owner.cableMaterial;
            plugA = new GameObject("Plug A mount").transform;
            plugB = new GameObject("Plug B mount").transform;
            plugA.SetParent(transform, false);
            plugB.SetParent(transform, false);
            Instantiate(owner.plugPrefab, plugA);
            Instantiate(owner.plugPrefab, plugB);
            var mating = Find(plugA, "PlugMatingPoint");
            matingOffset = mating ? plugA.InverseTransformPoint(mating.position) : Vector3.back * .107f;
            exitA = Find(plugA, "CableExit") ?? plugA;
            exitB = Find(plugB, "CableExit") ?? plugB;
        }

        static Transform Find(Transform root, string name) => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        void Fit(Transform plug, Vector3 anchor, Vector3 outward)
        {
            plug.rotation = Quaternion.LookRotation(outward, Mathf.Abs(outward.y) < .95f ? Vector3.up : Vector3.forward);
            plug.position = anchor - plug.rotation * matingOffset;
        }

        internal void Preview(PowerPort start, PowerPort target, Vector3 looseEnd)
        {
            Output = start;
            Input = target;
            Vector3 end = target ? target.Position : looseEnd;
            Vector3 outB = target ? target.Outward : (start.Position - end).normalized;
            if (outB.sqrMagnitude < .1f) outB = Vector3.back;
            Fit(plugA, start.Position, start.Outward);
            Fit(plugB, end, outB);
            Rebuild(start.Outward, outB);
        }

        internal void Complete(PowerPort output, PowerPort input)
        {
            completed = true;
            Preview(output, input, input.Position);
            tube.SetPropertyBlock(null);
            lastA = output.Position;
            lastB = input.Position;
        }

        internal void Tint(bool valid, bool hasTarget)
        {
            properties ??= new MaterialPropertyBlock();
            Color color = valid ? new Color(.34f, .85f, .58f) : hasTarget ? new Color(.95f, .24f, .15f) : new Color(.65f, .58f, .37f);
            properties.SetColor("_BaseColor", color);
            tube.SetPropertyBlock(properties);
        }

        void LateUpdate()
        {
            if (!completed) return;
            if (!Output || !Input || !Output.Available || !Input.Available)
            { network.Disconnect(this); return; }
            if ((lastA - Output.Position).sqrMagnitude + (lastB - Input.Position).sqrMagnitude < .00001f) return;
            Preview(Output, Input, Input.Position);
            lastA = Output.Position;
            lastB = Input.Position;
            if (Length > network.maximumCableLength + .05f) network.Disconnect(this);
        }

        void Rebuild(Vector3 outwardA, Vector3 outwardB)
        {
            route.Clear();
            Vector3 a = exitA.position, b = exitB.position;
            route.Add(a);
            Vector3 leadA = a + outwardA * .08f;
            Vector3 leadB = b + outwardB * .08f;
            route.Add(leadA);
            var waypoints = network.PlanRoute(leadA, leadB, Output, Input);
            bool routed = waypoints != null;
            waypoints ??= new[] { new Vector3(leadA.x, 0, leadA.z), new Vector3(leadB.x, 0, leadB.z) };
            float distance = 0;
            for (int i = 1; i < waypoints.Length; i++) distance += Vector2.Distance(new Vector2(waypoints[i - 1].x, waypoints[i - 1].z), new Vector2(waypoints[i].x, waypoints[i].z));
            float sag = distance * .35f + .15f;
            float walked = 0;
            for (int segment = 1; segment < waypoints.Length; segment++)
            {
                float length = Vector3.Distance(waypoints[segment - 1], waypoints[segment]);
                int count = Mathf.Clamp(Mathf.CeilToInt(length / .16f), 2, 80);
                for (int i = 1; i <= count; i++)
                {
                    if (segment == waypoints.Length - 1 && i == count) continue;
                    float t = Mathf.Clamp01((walked + length * i / count) / Mathf.Max(.001f, distance));
                    Vector3 point = Vector3.Lerp(waypoints[segment - 1], waypoints[segment], (float)i / count);
                    point.y = Mathf.Lerp(leadA.y, leadB.y, t) - Mathf.Sin(t * Mathf.PI) * sag;
                    point.y = Mathf.Max(point.y, network.SurfaceHeight(point, Output, Input) + .024f);
                    route.Add(point);
                }
                walked += length;
            }
            route.Add(leadB);
            route.Add(b);
            Length = 0;
            PathClear = routed;
            for (int i = 1; i < route.Count; i++)
            {
                Vector3 delta = route[i] - route[i - 1];
                Length += delta.magnitude;
                if (!network.SegmentClear(route[i - 1], route[i], Output, Input)) PathClear = false;
            }
            const int sides = 8;
            var vertices = new Vector3[route.Count * (sides + 1)];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[(route.Count - 1) * sides * 6];
            float travelled = 0;
            for (int i = 0; i < route.Count; i++)
            {
                Vector3 tangent = (route[Mathf.Min(i + 1, route.Count - 1)] - route[Mathf.Max(0, i - 1)]).normalized;
                Vector3 normal = Vector3.Cross(tangent, Vector3.up).normalized;
                if (normal.sqrMagnitude < .1f) normal = Vector3.Cross(tangent, Vector3.right).normalized;
                Vector3 binormal = Vector3.Cross(tangent, normal).normalized;
                if (i > 0) travelled += Vector3.Distance(route[i - 1], route[i]);
                for (int j = 0; j <= sides; j++)
                {
                    float angle = (float)j / sides * Mathf.PI * 2;
                    int index = i * (sides + 1) + j;
                    vertices[index] = transform.InverseTransformPoint(route[i] + (normal * Mathf.Cos(angle) + binormal * Mathf.Sin(angle)) * .015f);
                    uv[index] = new Vector2((float)j / sides, travelled);
                    if (i >= route.Count - 1 || j == sides) continue;
                    int k = (i * sides + j) * 6, next = index + sides + 1;
                    triangles[k] = index; triangles[k + 1] = index + 1; triangles[k + 2] = next;
                    triangles[k + 3] = index + 1; triangles[k + 4] = next + 1; triangles[k + 5] = next;
                }
            }
            mesh.Clear();
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        void OnDestroy()
        {
            if (mesh) Destroy(mesh);
        }
    }
}
