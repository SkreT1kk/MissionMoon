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
        [SerializeField, Min(.1f)] float throwChargeTime = 1.1f;
        [SerializeField, Min(0)] float minimumThrowSpeed = 2.5f;
        [SerializeField, Min(0)] float maximumThrowSpeed = 9f;
        const float ThrowChargeDelay = .18f;
        const float TapThrowSpeed = .75f;
        CarryableItem chargingItem;
        float throwSeconds;
        Collider[] ownerColliders;
        FirstPersonPlayer movement;
        CharacterController character;
        readonly RaycastHit[] releaseHits = new RaycastHit[24];
        public bool IsChargingThrow => chargingItem != null;
        public bool ShowThrowCharge => IsChargingThrow && throwSeconds >= .12f;
        public float ThrowCharge01 => IsChargingThrow ? Mathf.Clamp01((throwSeconds-ThrowChargeDelay)/Mathf.Max(.1f,throwChargeTime)) : 0;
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
        public CarryableItem VisibleItem => Available && !director.TabletInUse && !oxygen.Thrusting ? slots[Selected] : null;

        void Awake()
        {
            director = FindAnyObjectByType<MoonCrashDirector>();
            filter = director.airFilterMission;
            power = director.GetComponent<ShipPowerMission>();
            visual = GetComponent<AstronautPlayerVisual>();
            oxygen = GetComponent<OxygenReserve>();
            movement = GetComponent<FirstPersonPlayer>();
            character = GetComponent<CharacterController>();
            ownerColliders = GetComponentsInChildren<Collider>(true);
            items = FindObjectsByType<CarryableItem>(FindObjectsInactive.Include);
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
            if (!Available || director.TabletInUse || !Application.isFocused || Keyboard.current==null ||
                Cursor.lockState!=CursorLockMode.Locked || Time.timeScale<=0)
            { CancelThrowCharge(); return; }
            if (chargingItem && chargingItem!=VisibleItem) CancelThrowCharge();
            var keys=Keyboard.current;
            if (keys.digit1Key.wasPressedThisFrame) SelectSlot(0);
            if (keys.digit2Key.wasPressedThisFrame) SelectSlot(1);
            if (keys.digit3Key.wasPressedThisFrame) SelectSlot(2);
            if (keys.escapeKey.wasPressedThisFrame) { CancelThrowCharge(); return; }
            if (keys.qKey.wasPressedThisFrame) BeginThrowCharge();
            if (keys.qKey.isPressed) AdvanceThrowCharge(Time.deltaTime);
            if (keys.qKey.wasReleasedThisFrame) ReleaseThrow();
            else if (IsChargingThrow && !keys.qKey.isPressed) CancelThrowCharge();
        }

        public void SelectSlot(int index)
        {
            if (index >= 0 && index < slots.Length)
            {
                if (Selected!=index) CancelThrowCharge();
                Selected=index;
            }
        }

        public bool BeginThrowCharge()
        {
            CancelThrowCharge();
            if (!Available || !VisibleItem) return false;
            chargingItem=VisibleItem;
            throwSeconds=0;
            return true;
        }

        public void AdvanceThrowCharge(float seconds)
        {
            if (!chargingItem) return;
            if (!Available || chargingItem!=VisibleItem) { CancelThrowCharge(); return; }
            throwSeconds=Mathf.Min(throwSeconds+Mathf.Max(0,seconds),ThrowChargeDelay+Mathf.Max(.1f,throwChargeTime));
        }

        public void CancelThrowCharge() { chargingItem=null;throwSeconds=0; }

        public bool ReleaseThrow()
        {
            if (!chargingItem || chargingItem!=VisibleItem) { CancelThrowCharge();return false; }
            var item=chargingItem;
            float charge = ThrowCharge01;
            float releaseSpeed = Mathf.SmoothStep(TapThrowSpeed, minimumThrowSpeed, throwSeconds / ThrowChargeDelay);
            CancelThrowCharge();

            var aim=visual.view ? visual.view.transform : transform;
            Vector3 origin=(movement && movement.eye ? movement.eye.position : transform.position+Vector3.up*1.5f)
                + transform.right*.20f - Vector3.up*.12f;
            Vector3 target=aim.position+aim.forward*40;
            int count=Physics.RaycastNonAlloc(aim.position,aim.forward,releaseHits,40,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float nearest=40;
            for(int i=0;i<count;i++)
                if(!OwnedCollider(releaseHits[i].collider,item) && releaseHits[i].distance<nearest)
                {nearest=releaseHits[i].distance;target=releaseHits[i].point;}
            Vector3 direction=(target-origin).normalized;
            if(direction.sqrMagnitude<.5f) direction=aim.forward;
            float clearance=.68f;
            count=Physics.SphereCastNonAlloc(origin,item.ReleaseRadius,direction,releaseHits,clearance,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)
                if(!OwnedCollider(releaseHits[i].collider,item)) clearance=Mathf.Min(clearance,Mathf.Max(.03f,releaseHits[i].distance-.03f));
            Vector3 point=origin+direction*clearance;
            float speed = Mathf.Lerp(releaseSpeed, Mathf.Max(minimumThrowSpeed, maximumThrowSpeed), charge);
            Vector3 velocity=(direction+Vector3.up*.07f).normalized*speed + (character ? character.velocity : Vector3.zero);
            Quaternion rotation=aim.rotation*Quaternion.Euler(item.heldEuler);
            item.Throw(point,rotation,velocity,ownerColliders);
            slots[Selected]=null;
            return true;
        }

        bool OwnedCollider(Collider candidate,CarryableItem item)
        {
            return !candidate || candidate.transform.IsChildOf(transform) || candidate.transform.IsChildOf(item.transform);
        }

        void OnDisable() { CancelThrowCharge(); }

        public void DropSelected()
        {
            CancelThrowCharge();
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
            if (slot<0) return "ИНВЕНТАРЬ ПОЛОН · Q — БРОСИТЬ ПРЕДМЕТ";
            string prompt="E — ВЗЯТЬ "+nearest.displayName.ToUpperInvariant();
            if (pressed) PickUp(nearest);
            return prompt;
        }

        public bool PickUp(CarryableItem item)
        {
            if (!item || item.Stored) return false;
            CancelThrowCharge();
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
            CancelThrowCharge();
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
            if (IsChargingThrow) gripPosition += rotation*new Vector3(.025f,-.025f,-.12f)*ThrowCharge01;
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
