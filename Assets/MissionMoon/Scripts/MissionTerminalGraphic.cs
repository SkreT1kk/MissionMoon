using UnityEngine;
using UnityEngine.UI;

namespace MissionMoon
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MissionTerminalGraphic : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var r=rectTransform.rect;
            for(float y=r.yMin;y<r.yMax;y+=7)Quad(vh,r.xMin,y,r.xMax,y+1,new Color(.4f,.9f,.6f,.018f));
            for(float x=r.xMin;x<r.xMax;x+=96)Quad(vh,x,r.yMin,x+1,r.yMax,new Color(.3f,.7f,.5f,.024f));
        }
        static void Quad(VertexHelper vh,float x0,float y0,float x1,float y1,Color tint)
        {
            int i=vh.currentVertCount;
            vh.AddVert(new Vector3(x0,y0),tint,Vector2.zero);vh.AddVert(new Vector3(x0,y1),tint,Vector2.zero);
            vh.AddVert(new Vector3(x1,y1),tint,Vector2.zero);vh.AddVert(new Vector3(x1,y0),tint,Vector2.zero);
            vh.AddTriangle(i,i+1,i+2);vh.AddTriangle(i,i+2,i+3);
        }
    }
}
