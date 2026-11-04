using UnityEditor;
using UnityEngine;

namespace MissionMoon.Editor
{
    [CustomEditor(typeof(FirstPersonPlayer))]
    public sealed class FirstPersonPlayerEditor : UnityEditor.Editor
    {
        bool edit;
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var controller=((FirstPersonPlayer)target).GetComponent<CharacterController>();
            EditorGUILayout.Space();EditorGUILayout.LabelField("Капсула персонажа",EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            float height=EditorGUILayout.FloatField("Высота",controller.height);
            float radius=EditorGUILayout.FloatField("Радиус",controller.radius);
            var center=EditorGUILayout.Vector3Field("Центр",controller.center);
            if(EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(controller,"Edit player capsule");controller.radius=Mathf.Max(.02f,radius);controller.height=Mathf.Max(controller.radius*2,height);controller.center=center;
                PrefabUtility.RecordPrefabInstancePropertyModifications(controller);EditorUtility.SetDirty(controller);
            }
            if(GUILayout.Button(edit?"Завершить редактирование капсулы":"Редактировать капсулу в Scene"))
            {edit=!edit;Tools.hidden=edit;SceneView.RepaintAll();}
            EditorGUILayout.HelpBox("Зелёные ручки: верх/низ — высота, сбоку — радиус. Стрелки в центре смещают капсулу. Размер хранится в Character Controller.",MessageType.Info);
        }
        void OnDisable(){Tools.hidden=false;}
        void OnSceneGUI()
        {
            var player=(FirstPersonPlayer)target;var c=player.GetComponent<CharacterController>();
            using(new Handles.DrawingScope(Color.green,player.transform.localToWorldMatrix))
            {
                float half=Mathf.Max(0,c.height*.5f-c.radius);
                var top=c.center+Vector3.up*half;var bottom=c.center-Vector3.up*half;
                Handles.DrawWireDisc(top,Vector3.up,c.radius);Handles.DrawWireDisc(bottom,Vector3.up,c.radius);
                foreach(var v in new[]{Vector3.forward,Vector3.right})
                {
                    Handles.DrawLine(top+v*c.radius,bottom+v*c.radius);Handles.DrawLine(top-v*c.radius,bottom-v*c.radius);
                    var normal=Vector3.Cross(v,Vector3.up);
                    Handles.DrawWireArc(top,normal,v,180,c.radius);Handles.DrawWireArc(bottom,-normal,v,180,c.radius);
                }
                if(!edit)return;
                EditorGUI.BeginChangeCheck();
                var center=Handles.PositionHandle(c.center,Quaternion.identity);
                float size=HandleUtility.GetHandleSize(player.transform.TransformPoint(c.center))*.12f;
                var upper=Handles.Slider(c.center+Vector3.up*c.height*.5f,Vector3.up,size,Handles.DotHandleCap,0);
                var lower=Handles.Slider(c.center-Vector3.up*c.height*.5f,Vector3.down,size,Handles.DotHandleCap,0);
                float radius=Handles.ScaleSlider(c.radius,c.center,Vector3.right,Quaternion.identity,size*3,0);
                if(EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(c,"Resize player capsule");c.radius=Mathf.Max(.02f,radius);c.height=Mathf.Max(c.radius*2,upper.y-lower.y);c.center=center+Vector3.up*((upper.y+lower.y)*.5f-c.center.y);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(c);EditorUtility.SetDirty(c);
                }
            }
        }
    }
}
