using UnityEngine;
using UnityEngine.InputSystem;

namespace MissionMoon
{
    [DefaultExecutionOrder(30)]
    public sealed class RightHandInventory : MonoBehaviour
    {
        [SerializeField] Mesh bodyWithoutHand;
        Mesh bodyWithHand;
        Transform sleeve;
        Mesh sleeveMesh;
        public int Selected { get; private set; }
        public bool Holding => VisibleItem != null;
        CarryableItem[] items;
        readonly CarryableItem[] slots = new CarryableItem[3];
        MoonCrashDirector director;
        AirFilterMission filter;
        ShipPowerMission power;

        AstronautPlayerVisual visual;
        OxygenReserve oxygen;
        Transform hand, forearm, upperArm, glove, heldModel;
        CarryableItem displayed;
        bool Available => director && director.InControl && !visual.IsSeated;
        public CarryableItem VisibleItem => Available && !oxygen.Thrusting ? slots[Selected] : null;

        void Awake()
        {
            director = FindAnyObjectByType<MoonCrashDirector>();
            filter = director.airFilterMission;
            power = director.GetComponent<ShipPowerMission>();
            visual = GetComponent<AstronautPlayerVisual>();
            oxygen = GetComponent<OxygenReserve>();
            items = FindObjectsByType<CarryableItem>(FindObjectsInactive.Include,FindObjectsSortMode.None);
        }

        void Start()
        {
            string side = ".R";
            float rightmost = float.NegativeInfinity;
            foreach (var bone in visual.body.bones)
            {
                if (!bone.name.StartsWith("UpperArm",System.StringComparison.Ordinal)) continue;
                float x=transform.InverseTransformPoint(bone.position).x;
                if (x>rightmost) { rightmost=x;side=bone.name.Substring(bone.name.Length-2); }
            }
            foreach (var bone in visual.body.bones)
            {
                if (bone.name=="Hand"+side) hand=bone;
                if (bone.name=="Forearm"+side) forearm=bone;
                if (bone.name=="UpperArm"+side) upperArm=bone;
            }
            bodyWithHand=visual.body.sharedMesh;
            var arm=new GameObject("Equipped right sleeve",typeof(MeshFilter),typeof(MeshRenderer));
            arm.name="Equipped right sleeve";
            sleeve=arm.transform;
            sleeveMesh=CreateSleeveMesh();
            arm.GetComponent<MeshFilter>().sharedMesh=sleeveMesh;
            arm.GetComponent<Renderer>().sharedMaterial=visual.body.sharedMaterials[0];
            arm.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            arm.SetActive(false);
        }

        public string SlotName(int index) => slots[index] ? slots[index].displayName : "";
        bool Reserved(int index) => index==0 && filter && filter.Carrying || index==1 && power && power.Carrying;

        void Update()
        {
            for (int i=0;i<slots.Length;i++)
            {
                if (!Reserved(i) || !slots[i]) continue;
                var item=slots[i];
                slots[i]=null;
                int free=FreeSlot();
                if (free>=0) slots[free]=item;
                else DropItem(item);
            }
            if (!Available || !Application.isFocused || Keyboard.current==null) return;
            var keys=Keyboard.current;
            if (keys.digit1Key.wasPressedThisFrame) SelectSlot(0);
            if (keys.digit2Key.wasPressedThisFrame) SelectSlot(1);
            if (keys.digit3Key.wasPressedThisFrame) SelectSlot(2);
            if (keys.qKey.wasPressedThisFrame) DropSelected();
        }

        public void SelectSlot(int index)
        {
            if (index >= 0 && index < slots.Length) Selected=index;
        }

        public void DropSelected()
        {
            if (!slots[Selected]) return;
            DropItem(slots[Selected]);
            slots[Selected]=null;
        }

        public string Interact(Vector3 reach,bool pressed)
        {
            if (!Available) return "";
            CarryableItem nearest=null;
            float distance=2.2f;
            foreach (var item in items)
            {
                if (!item || item.Stored || !item.gameObject.activeInHierarchy) continue;
                float candidate=Vector3.Distance(reach,item.transform.position);
                if (candidate<distance) { nearest=item;distance=candidate; }
            }
            if (!nearest) return "";
            int slot=FreeSlot();
            if (slot<0) return "ИНВЕНТАРЬ ПОЛОН · Q — ПОЛОЖИТЬ ПРЕДМЕТ";
            string prompt="E — ВЗЯТЬ "+nearest.displayName.ToUpperInvariant();
            if (pressed) PickUp(nearest);
            return prompt;
        }

        public bool PickUp(CarryableItem item)
        {
            if (!item || item.Stored) return false;
            int free=FreeSlot();
            if (free<0) return false;
            slots[free]=item;
            Selected=free;
            item.Store(transform);
            return true;
        }

        int FreeSlot()
        {
            if (!slots[Selected] && !Reserved(Selected)) return Selected;
            for(int i=0;i<slots.Length;i++) if (!slots[i] && !Reserved(i)) return i;
            return -1;
        }

        void DropItem(CarryableItem item)
        {
            var point=transform.position+transform.forward*.90f+Vector3.up*.65f;
            item.Drop(point);
        }

        public void ResetInventory()
        {
            foreach(var item in items) if(item) item.ResetItem();
            for(int i=0;i<slots.Length;i++) slots[i]=null;
            Selected=0;
        }

        void LateUpdate()
        {
            var item=VisibleItem;
            if(item!=displayed)
            {
                if(heldModel) Destroy(heldModel.gameObject);
                if(glove) Destroy(glove.gameObject);
                heldModel=glove=null;
                displayed=item;
                if(item && item.gripModel)
                {
                    heldModel=Instantiate(item.model).transform;
                    heldModel.name="Equipped • "+item.displayName;
                    glove=Instantiate(item.gripModel).transform;
                    glove.name="Right grip • "+item.displayName;
                }
            }
            if(bodyWithoutHand) visual.body.sharedMesh=item ? bodyWithoutHand : bodyWithHand;
            if(sleeve) sleeve.gameObject.SetActive(item && visual.IsFirstPerson);
            if(!item || !heldModel || !glove || !hand) return;

            float viewScale=visual.IsFirstPerson ? .76f : 1f;
            float scale=item.heldScale*viewScale;
            float handScale=item.gloveScale*viewScale;
            Quaternion rotation=(visual.IsFirstPerson ? visual.view.transform.rotation : transform.rotation)*Quaternion.Euler(item.heldEuler);
            var axis=rotation*item.gripAxis.normalized;
            var palmForward=Vector3.ProjectOnPlane(rotation*item.palmDirection,axis).normalized;
            if(palmForward.sqrMagnitude<.01f) palmForward=rotation*Vector3.right;
            Quaternion gripRotation=Quaternion.LookRotation(palmForward,axis);
            Vector3 gripPosition;
            if(visual.IsFirstPerson)
            {
                gripPosition=visual.view.transform.TransformPoint(item.viewPosition);
            }
            else
            {
                var aim=transform.TransformDirection(new Vector3(.13f,-.62f,.77f));
                Aim(upperArm,forearm,aim);
                Aim(forearm,hand,aim);
                gripPosition=hand.position-gripRotation*(item.wrist*handScale);
            }
            glove.localScale=Vector3.one*handScale;
            glove.SetPositionAndRotation(gripPosition,gripRotation);
            heldModel.localScale=Vector3.one*scale;
            heldModel.SetPositionAndRotation(gripPosition-rotation*(item.grip*scale),rotation);
            if(visual.IsFirstPerson)
            {
                var wrist=gripPosition+gripRotation*(item.wrist*handScale);
                var end=visual.view.transform.TransformPoint(new Vector3(.75f,-.62f,-.16f));
                var direction=end-wrist;
                sleeve.SetPositionAndRotation((wrist+end)*.5f,Quaternion.FromToRotation(Vector3.up,direction.normalized));
                sleeve.localScale=new Vector3(1,direction.magnitude,1);
            }
            var shadows=visual.IsFirstPerson ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
            foreach(var renderer in glove.GetComponentsInChildren<Renderer>()) renderer.shadowCastingMode=shadows;
            foreach(var renderer in heldModel.GetComponentsInChildren<Renderer>()) renderer.shadowCastingMode=shadows;
        }

        static Mesh CreateSleeveMesh()
        {
            const int sides=32;
            float[] lengths={-.5f,-.48f,-.40f,-.18f,.18f,.42f,.5f};
            float[] radii={.051f,.065f,.073f,.084f,.092f,.090f,.075f};
            var vertices=new Vector3[sides*lengths.Length];
            var triangles=new int[(lengths.Length-1)*sides*6];
            int cursor=0;
            for(int ring=0;ring<lengths.Length;ring++)
            for(int side=0;side<sides;side++)
            {
                float angle=side*Mathf.PI*2/sides;
                int v=ring*sides+side;
                vertices[v]=new Vector3(Mathf.Cos(angle)*radii[ring],lengths[ring],Mathf.Sin(angle)*radii[ring]);
                if(ring==lengths.Length-1) continue;
                int next=ring*sides+(side+1)%sides;
                triangles[cursor++]=v;triangles[cursor++]=next+sides;triangles[cursor++]=next;
                triangles[cursor++]=v;triangles[cursor++]=v+sides;triangles[cursor++]=next+sides;
            }
            var mesh=new Mesh {name="Padded suit sleeve",vertices=vertices,triangles=triangles};
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static void Aim(Transform joint,Transform next,Vector3 direction)
        {
            if(joint && next) joint.rotation=Quaternion.FromToRotation(next.position-joint.position,direction)*joint.rotation;
        }

        void OnDestroy()
        {
            if(heldModel) Destroy(heldModel.gameObject);
            if(glove) Destroy(glove.gameObject);
            if(sleeve) Destroy(sleeve.gameObject);
            if(sleeveMesh) Destroy(sleeveMesh);
            if(visual && bodyWithHand) visual.body.sharedMesh=bodyWithHand;
        }
    }
}
