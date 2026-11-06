using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MissionMoon
{
    // Each region can be tinted independently by the player's damage system.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class AstronautStatusGraphic : Graphic
    {
        public enum BodyPart { Head, Torso, LeftArm, RightArm, LeftLeg, RightLeg }

        static readonly (Vector2 Point, BodyPart Part)[] Silhouette = CreateSilhouette();
        static readonly (Vector2 Point, BodyPart Part)[] Visor = CreateVisor();
        readonly List<float> hatchIntersections = new List<float>(8);
        readonly float[] damage = new float[6];
        static readonly Color Healthy = new Color32(255, 255, 255, 245);
        static readonly Color Injured = new Color32(255, 99, 85, 220);
        static readonly Color Edge = new Color32(24, 29, 37, 235);
        static readonly Color Hatch = new Color32(255, 255, 255, 118);
        static readonly Color VisorGlint = new Color32(255, 255, 255, 155);

        public void SetDamage(BodyPart part, float fraction)
        {
            int index = (int)part;
            if (index < 0 || index >= damage.Length) return;
            fraction = Mathf.Clamp01(fraction);
            if (damage[index] == fraction) return;
            damage[index] = fraction;
            SetVerticesDirty();
        }

        public void ClearDamage()
        {
            System.Array.Clear(damage, 0, damage.Length);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            DrawHatching(mesh);
            Stroke(mesh, Silhouette, 5.3f, 3f);
            Stroke(mesh, Visor, 4.3f, 2.1f);
            Line(mesh, new Vector2(44, 207), new Vector2(53, 210), VisorGlint * color, 1.7f);
            Line(mesh, new Vector2(41, 98), new Vector2(79, 98), Tint(BodyPart.Torso), 2f);
        }

        void DrawHatching(VertexHelper mesh)
        {
            const float slope = .66f;
            Color tint = Hatch * color;
            for (float offset = -68f; offset < 240f; offset += 10f)
            {
                hatchIntersections.Clear();
                CollectHatchIntersections(Silhouette, slope, offset);
                CollectHatchIntersections(Visor, slope, offset);
                hatchIntersections.Sort();

                // Pair the crossings so gaps between limbs and the visor stay open.
                for (int i = 0; i + 1 < hatchIntersections.Count; i += 2)
                {
                    float from = hatchIntersections[i] + .8f;
                    float to = hatchIntersections[i + 1] - .8f;
                    if (to > from)
                        Line(mesh, new Vector2(from, slope * from + offset),
                            new Vector2(to, slope * to + offset), tint, 1.65f);
                }
            }
        }

        void CollectHatchIntersections((Vector2 Point, BodyPart Part)[] path, float slope, float offset)
        {
            for (int i = 1; i < path.Length; i++)
            {
                Vector2 from = path[i - 1].Point;
                Vector2 to = path[i].Point;
                float fromHeight = from.y - slope * from.x;
                float toHeight = to.y - slope * to.x;
                if ((fromHeight > offset) == (toHeight > offset)) continue;
                float t = (offset - fromHeight) / (toHeight - fromHeight);
                hatchIntersections.Add(Mathf.Lerp(from.x, to.x, t));
            }
        }

        void Stroke(VertexHelper mesh, (Vector2 Point, BodyPart Part)[] path, float edgeWidth, float strokeWidth)
        {
            Color edge = Edge * color;
            for (int i = 1; i < path.Length; i++)
                Line(mesh, path[i - 1].Point, path[i].Point, edge, edgeWidth);
            for (int i = 1; i < path.Length; i++)
                Line(mesh, path[i - 1].Point, path[i].Point, Tint(path[i].Part), strokeWidth);
        }

        Color Tint(BodyPart part) => Color.Lerp(Healthy, Injured, damage[(int)part]) * color;

        static (Vector2 Point, BodyPart Part)[] CreateSilhouette()
        {
            var path = new List<(Vector2, BodyPart)> { (new Vector2(60, 231), BodyPart.Head) };
            AddCurve(path, new Vector2(103,231), new Vector2(106,185), new Vector2(83,173), BodyPart.Head);
            AddCurve(path, new Vector2(101,171), new Vector2(106,148), new Vector2(111,127), BodyPart.RightArm);
            AddCurve(path, new Vector2(118,107), new Vector2(104,103), new Vector2(98,118), BodyPart.RightArm);
            AddCurve(path, new Vector2(94,128), new Vector2(92,138), new Vector2(87,144), BodyPart.RightArm);
            AddCurve(path, new Vector2(89,122), new Vector2(89,103), new Vector2(84,86), BodyPart.Torso);
            AddCurve(path, new Vector2(85,64), new Vector2(85,43), new Vector2(89,27), BodyPart.RightLeg);
            AddCurve(path, new Vector2(96,11), new Vector2(67,10), new Vector2(67,26), BodyPart.RightLeg);
            AddCurve(path, new Vector2(66,43), new Vector2(67,69), new Vector2(60,75), BodyPart.RightLeg);
            AddCurve(path, new Vector2(53,69), new Vector2(54,43), new Vector2(53,26), BodyPart.LeftLeg);
            AddCurve(path, new Vector2(53,10), new Vector2(24,11), new Vector2(31,27), BodyPart.LeftLeg);
            AddCurve(path, new Vector2(35,43), new Vector2(35,64), new Vector2(36,86), BodyPart.LeftLeg);
            AddCurve(path, new Vector2(31,103), new Vector2(31,122), new Vector2(33,144), BodyPart.Torso);
            AddCurve(path, new Vector2(28,138), new Vector2(26,128), new Vector2(22,118), BodyPart.LeftArm);
            AddCurve(path, new Vector2(16,103), new Vector2(2,107), new Vector2(9,127), BodyPart.LeftArm);
            AddCurve(path, new Vector2(14,148), new Vector2(19,171), new Vector2(37,173), BodyPart.LeftArm);
            AddCurve(path, new Vector2(14,185), new Vector2(17,231), new Vector2(60,231), BodyPart.Head);
            return path.ToArray();
        }

        static (Vector2 Point, BodyPart Part)[] CreateVisor()
        {
            var path = new List<(Vector2, BodyPart)> { (new Vector2(36, 205), BodyPart.Head) };
            AddCurve(path, new Vector2(40,218), new Vector2(80,218), new Vector2(84,205), BodyPart.Head);
            AddCurve(path, new Vector2(85,185), new Vector2(35,185), new Vector2(36,205), BodyPart.Head);
            return path.ToArray();
        }

        static void AddCurve(List<(Vector2 Point, BodyPart Part)> path, Vector2 controlA, Vector2 controlB,
            Vector2 to, BodyPart part)
        {
            Vector2 from = path[path.Count - 1].Point;
            for (int i = 1; i <= 16; i++)
            {
                float t = i / 16f;
                float u = 1f - t;
                Vector2 point = u * u * u * from + 3f * u * u * t * controlA
                    + 3f * u * t * t * controlB + t * t * t * to;
                path.Add((point, part));
            }
        }

        void Line(VertexHelper mesh, Vector2 from, Vector2 to, Color tint, float width)
        {
            Vector2 direction = (to - from).normalized;
            Vector2 normal = new Vector2(-direction.y, direction.x) * (width * .5f);
            int start = mesh.currentVertCount;
            Vertex(mesh, from - normal, tint);
            Vertex(mesh, from + normal, tint);
            Vertex(mesh, to + normal, tint);
            Vertex(mesh, to - normal, tint);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }

        void Vertex(VertexHelper mesh, Vector2 point, Color tint)
        {
            Rect rect = rectTransform.rect;
            var vertex = UnityEngine.UIVertex.simpleVert;
            vertex.position = new Vector3(rect.xMin + point.x / 120 * rect.width,
                rect.yMin + point.y / 240 * rect.height, 0);
            vertex.color = tint;
            mesh.AddVert(vertex);
        }

    }
}
