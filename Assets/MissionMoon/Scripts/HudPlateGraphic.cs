using UnityEngine;
using UnityEngine.UI;

namespace MissionMoon
{
    // Slightly uneven edges keep the plates in the same style as the drawn HUD icons.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class HudPlateGraphic : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = rectTransform.rect;
            var points = new[] {
                new Vector2(r.xMin + 1, r.yMax - 1), new Vector2(r.xMax - 9, r.yMax),
                new Vector2(r.xMax, r.yMax - 8), new Vector2(r.xMax - 1, r.yMin + 1),
                new Vector2(r.xMin + 8, r.yMin), new Vector2(r.xMin, r.yMin + 8) };
            foreach (var p in points) mesh.AddVert(p, color, Vector2.zero);
            for (int i = 1; i < points.Length - 1; i++) mesh.AddTriangle(0, i, i + 1);
            var edge = new Color(1, .88f, .7f, .12f * color.a);
            for (int i = 0; i < points.Length; i++) Line(mesh, points[i], points[(i + 1) % points.Length], edge, 1);
            Line(mesh, points[0] + Vector2.right * 14, points[0] + Vector2.right * 44,
                new Color(1, .7f, .3f, .75f * color.a), 2);
        }

        static void Line(VertexHelper mesh, Vector2 a, Vector2 b, Color tint, float width)
        {
            Vector2 d = (b - a).normalized;
            Vector2 n = new Vector2(-d.y, d.x) * width * .5f;
            int start = mesh.currentVertCount;
            mesh.AddVert(a - n, tint, Vector2.zero);
            mesh.AddVert(a + n, tint, Vector2.zero);
            mesh.AddVert(b + n, tint, Vector2.zero);
            mesh.AddVert(b - n, tint, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
