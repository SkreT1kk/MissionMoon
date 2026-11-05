using UnityEngine;

namespace MissionMoon
{
    // Each region can be tinted independently by the player's damage system.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class AstronautStatusGraphic : UnityEngine.UI.Graphic
    {
        public enum BodyPart { Head, Torso, LeftArm, RightArm, LeftLeg, RightLeg }

        readonly float[] damage = new float[6];
        static readonly Color Healthy = new Color32(225, 235, 235, 155);
        static readonly Color Injured = new Color32(255, 99, 85, 220);

        public void SetDamage(BodyPart part, float fraction)
        {
            int index = (int)part;
            if (index < 0 || index >= damage.Length) return;
            damage[index] = Mathf.Clamp01(fraction);
            SetVerticesDirty();
        }

        public void ClearDamage()
        {
            System.Array.Clear(damage, 0, damage.Length);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
        {
            mesh.Clear();
            // One continuous, rounded outline: oversized helmet, mittens and little boots.
            var point = new Vector2(60, 231);
            Curve(mesh, ref point, new Vector2(103,231), new Vector2(106,185), new Vector2(83,173), BodyPart.Head);
            Curve(mesh, ref point, new Vector2(101,171), new Vector2(106,148), new Vector2(111,127), BodyPart.RightArm);
            Curve(mesh, ref point, new Vector2(118,107), new Vector2(104,103), new Vector2(98,118), BodyPart.RightArm);
            Curve(mesh, ref point, new Vector2(94,128), new Vector2(92,138), new Vector2(87,144), BodyPart.RightArm);
            Curve(mesh, ref point, new Vector2(89,122), new Vector2(89,103), new Vector2(84,86), BodyPart.Torso);
            Curve(mesh, ref point, new Vector2(85,64), new Vector2(85,43), new Vector2(89,27), BodyPart.RightLeg);
            Curve(mesh, ref point, new Vector2(96,11), new Vector2(67,10), new Vector2(67,26), BodyPart.RightLeg);
            Curve(mesh, ref point, new Vector2(66,43), new Vector2(67,69), new Vector2(60,75), BodyPart.RightLeg);
            Curve(mesh, ref point, new Vector2(53,69), new Vector2(54,43), new Vector2(53,26), BodyPart.LeftLeg);
            Curve(mesh, ref point, new Vector2(53,10), new Vector2(24,11), new Vector2(31,27), BodyPart.LeftLeg);
            Curve(mesh, ref point, new Vector2(35,43), new Vector2(35,64), new Vector2(36,86), BodyPart.LeftLeg);
            Curve(mesh, ref point, new Vector2(31,103), new Vector2(31,122), new Vector2(33,144), BodyPart.Torso);
            Curve(mesh, ref point, new Vector2(28,138), new Vector2(26,128), new Vector2(22,118), BodyPart.LeftArm);
            Curve(mesh, ref point, new Vector2(16,103), new Vector2(2,107), new Vector2(9,127), BodyPart.LeftArm);
            Curve(mesh, ref point, new Vector2(14,148), new Vector2(19,171), new Vector2(37,173), BodyPart.LeftArm);
            Curve(mesh, ref point, new Vector2(14,185), new Vector2(17,231), new Vector2(60,231), BodyPart.Head);
            // A single soft visor line is the only interior detail.
            point = new Vector2(36, 205);
            Curve(mesh, ref point, new Vector2(40,218), new Vector2(80,218), new Vector2(84,205), BodyPart.Head);
            Curve(mesh, ref point, new Vector2(85,185), new Vector2(35,185), new Vector2(36,205), BodyPart.Head);
        }

        Color Tint(BodyPart part) => Color.Lerp(Healthy, Injured, damage[(int)part]) * color;

        void Curve(UnityEngine.UI.VertexHelper mesh, ref Vector2 from, Vector2 controlA, Vector2 controlB,
            Vector2 to, BodyPart part)
        {
            Color tint = Tint(part);
            Vector2 previous = from;
            for (int i = 1; i <= 16; i++)
            {
                float t = i / 16f, u = 1 - t;
                Vector2 next = u*u*u*from + 3*u*u*t*controlA + 3*u*t*t*controlB + t*t*t*to;
                Line(mesh, previous, next, tint, 1.9f);
                previous = next;
            }
            from = to;
        }

        void Line(UnityEngine.UI.VertexHelper mesh, Vector2 from, Vector2 to, Color tint, float width)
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

        void Vertex(UnityEngine.UI.VertexHelper mesh, Vector2 point, Color tint)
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
