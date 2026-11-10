using UnityEngine;
using UnityEngine.InputSystem;

namespace MissionMoon
{
    [DefaultExecutionOrder(30)]
    public sealed class RightHandInventory : MonoBehaviour
    {
        [SerializeField] CarryableItem startingPickaxe;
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
        readonly System.Collections.Generic.List<CarryableItem> items = new();
        readonly System.Collections.Generic.List<CarryableItem> minedDrops = new();
        float miningSwingUntil;
        float miningSwingDuration = .28f;
        readonly CarryableItem[] slots = new CarryableItem[3];
        MoonCrashDirector director;
        LunarEconomy economy;
        AirFilterMission filter;
        ShipPowerMission power;

        AstronautPlayerVisual visual;
        OxygenReserve oxygen;
        Transform hand, forearm, upperArm, glove, heldModel;
        CarryableItem displayed;
        PalmThrustEffects thrustEffects;
        float equipPose;
        public bool BlocksThrustHands => glove && equipPose > .001f;
        bool Available => director && director.InControl && !visual.IsSeated;
        public CarryableItem VisibleItem => Available && !director.TabletInUse && !director.WiringInUse && !oxygen.Thrusting ? slots[Selected] : null;

        void Awake()
        {
            director = FindAnyObjectByType<MoonCrashDirector>();
            economy = director.GetComponent<LunarEconomy>();
            filter = director.airFilterMission;
            power = director.GetComponent<ShipPowerMission>();
            visual = GetComponent<AstronautPlayerVisual>();
            oxygen = GetComponent<OxygenReserve>();
            movement = GetComponent<FirstPersonPlayer>();
            thrustEffects = GetComponent<PalmThrustEffects>();
            character = GetComponent<CharacterController>();
            ownerColliders = GetComponentsInChildren<Collider>(true);
            items.AddRange(FindObjectsByType<CarryableItem>(FindObjectsInactive.Include));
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

        public CarryableItem SlotItem(int index) => index >= 0 && index < slots.Length ? slots[index] : null;
        internal void ClearCheckpointSlots()
        {
            CancelThrowCharge();
            System.Array.Clear(slots, 0, slots.Length);
            RefreshHeldVisual();
        }
        internal void RestoreCheckpointSlot(int index, CarryableItem item)
        {
            if (index < 0 || index >= slots.Length || !item) return;
            slots[index] = item;
            item.Store(transform);
        }
        public string SlotName(int index) => slots[index] ? slots[index].displayName : "";
        bool Reserved(int index) => index==0 && filter && filter.Carrying || index==1 && power && power.Carrying;

        void Update()
        {
            if (PauseMenu.BlocksGameplayInput) { CancelThrowCharge(); return; }
            for (int i=0;i<slots.Length;i++)
            {
                if (!Reserved(i) || !slots[i]) continue;
                var item=slots[i];
                slots[i]=null;
                int free=FreeSlot();
                if (free>=0) slots[free]=item;
                else DropItem(item);
            }
            if (!Available || director.TabletInUse || director.PlacementInUse || director.WiringInUse || !Application.isFocused || Keyboard.current==null ||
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
                if(slots[index]&&visual)visual.ForceFirstPerson();
            }
        }

        public bool BeginThrowCharge()
        {
            CancelThrowCharge();
            if (Available && Selected == 1 && power && power.Carrying)
                return power.DropPanel(visual.view.transform);
            if (!Available || !VisibleItem) return false;
            visual.ForceFirstPerson();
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

        internal void RegisterSpawnedItem(CarryableItem item)
        {
            items.Add(item);
            minedDrops.Add(item);
        }

        internal void PlayRepairSwing()
        {
            GameAudio.Play(AudioCue.Repair);
            visual.ForceFirstPerson();
            miningSwingDuration = .28f;
            miningSwingUntil = Time.time + miningSwingDuration;
        }

        internal string MineAt(Camera camera, bool pressed)
        {
            if (!Available || director.TabletInUse || oxygen.Thrusting || IsChargingThrow ||
                Cursor.lockState != CursorLockMode.Locked) return "";
            if (!economy || !economy.TryAim(3.2f, out var hit)) return "";
            var rubble = hit.collider.GetComponentInParent<CaveRubbleRock>();
            if (rubble && !rubble.Broken)
            {
                var drill = VisibleItem;
                if (!drill || drill.supplyItem != SupplyItemId.Drill) return "КАМЕННЫЙ ЗАВАЛ · НУЖНА ДРЕЛЬ";
                if(pressed)visual.ForceFirstPerson();
                if (pressed && Time.time >= miningSwingUntil)
                {
                    if (!economy.ConsumeDrillCharge(.015f)) return "ДРЕЛЬ РАЗРЯЖЕНА · E — ЗАРЯДИТЬ АККУМУЛЯТОРОМ";
                    miningSwingDuration = .18f;
                    miningSwingUntil = Time.time + miningSwingDuration;
                    rubble.Cut(hit.point, hit.normal);
                    GameAudio.DrillAt(hit.point);
                    if (rubble.Broken) return "КАМЕНЬ РАЗБИТ · ПРОХОД ОСВОБОЖДАЕТСЯ";
                }
                return $"УДЕРЖИВАЙ ЛКМ — РАЗБИРАТЬ ЗАВАЛ · {rubble.Progress * 100:0}%";
            }
            if (!economy.TryAim(2.6f, out hit)) return "";
            var rock = hit.collider.GetComponentInParent<LunarRock>();
            if (!rock || !rock.CanMineIron) return "";
            var tool = VisibleItem;
            if (!tool || !tool.canMineIron) return "ЖЕЛЕЗНАЯ РУДА · НУЖНА КИРКА";
            if(pressed)visual.ForceFirstPerson();
            if (pressed && Time.time >= miningSwingUntil)
            {
                bool drill = tool.supplyItem == SupplyItemId.Drill;
                if (drill && (!economy || !economy.ConsumeDrillCharge())) return "БУР РАЗРЯЖЕН · E — ЗАРЯДКА АККУМУЛЯТОРОМ";
                miningSwingDuration = drill ? .14f : .28f;
                miningSwingUntil = Time.time + miningSwingDuration;
                rock.MineIron(hit.collider, this);
                if (drill) GameAudio.DrillAt(hit.point);
                else GameAudio.Play(AudioCue.Strike, hit.point);
                if (!rock.CanMineIron) return "РУДА ДОБЫТА · E — ПОДОБРАТЬ";
            }
            return $"ЛКМ — {(tool.supplyItem == SupplyItemId.Drill ? "БУРИТЬ" : "УДАРИТЬ КИРКОЙ")} · {rock.MiningHits}/{LunarRock.HitsToMine}";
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
            if (slot<0 && nearest.material == IronMaterial.None) return "ИНВЕНТАРЬ ПОЛОН · Q — БРОСИТЬ ПРЕДМЕТ";
            string prompt="E — ВЗЯТЬ "+nearest.displayName.ToUpperInvariant();
            if (pressed) PickUp(nearest);
            return prompt;
        }

        public bool PickUp(CarryableItem item)
        {
            if (!item || item.Stored) return false;
            if (item.material != IronMaterial.None) return economy && economy.Collect(item);
            CancelThrowCharge();
            int free=FreeSlot();
            if (free<0) return false;
            slots[free]=item;
            Selected=free;
            if(visual)visual.ForceFirstPerson();
            item.Store(transform);
            return true;
        }

        internal bool TransferSelectedTo(CarryableItem item, Transform owner)
        {
            if (!item || slots[Selected] != item) return false;
            slots[Selected] = null;
            CancelThrowCharge();
            RefreshHeldVisual();
            item.Store(owner);
            GameAudio.Play(AudioCue.Use);
            return true;
        }

        internal bool ReceiveStoredItem(CarryableItem item)
        {
            if (!item || !item.Stored || System.Array.IndexOf(slots, item) >= 0) return false;
            int free = FreeSlot();
            if (free < 0) return false;
            slots[free] = item;
            Selected = free;
            item.Store(transform);
            RefreshHeldVisual();
            GameAudio.Play(AudioCue.Pickup);
            return true;
        }

        internal void RefreshHeldVisual()
        {
            if (heldModel) Destroy(heldModel.gameObject);
            if (glove) Destroy(glove.gameObject);
            heldModel = glove = null;
            displayed = null;
            equipPose = 0;
        }

        internal bool ConsumeSelected(CarryableItem item)
        {
            if (!item || slots[Selected] != item) return false;
            slots[Selected] = null;
            items.Remove(item);
            minedDrops.Remove(item);
            CancelThrowCharge();
            RefreshHeldVisual();
            item.gameObject.SetActive(false);
            Destroy(item.gameObject);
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
            miningSwingUntil = 0;
            foreach (var drop in minedDrops)
            {
                items.Remove(drop);
                if (!drop) continue;
                drop.gameObject.SetActive(false);
                Destroy(drop.gameObject);
            }
            minedDrops.Clear();
            items.RemoveAll(item => !item);
            foreach(var item in items) if(item) item.ResetItem();
            for(int i=0;i<slots.Length;i++) slots[i]=null;
            Selected=2;
            if (startingPickaxe && !items.Exists(item => item && item.canMineIron && item.supplyItem == SupplyItemId.None))
                items.Add(Instantiate(startingPickaxe));
            foreach (var item in items)
            {
                if (!item || !item.canMineIron || item.supplyItem != SupplyItemId.None) continue;
                slots[2] = item;
                item.Store(transform);
                break;
            }
        }

        void LateUpdate()
        {
            var requested = VisibleItem;
            bool waitingForThrust = thrustEffects && thrustEffects.PresentationPose > .001f;
            bool changing = requested != displayed || waitingForThrust;
            if (displayed && !displayed.Stored) equipPose = 0;
            equipPose = Mathf.MoveTowards(equipPose, changing ? 0 : requested ? 1 : 0, Time.deltaTime * 5f);
            if (changing && equipPose <= .001f)
            {
                if(heldModel) Destroy(heldModel.gameObject);
                if(glove) Destroy(glove.gameObject);
                heldModel=glove=null;
                displayed = waitingForThrust ? null : requested;
                var itemToCreate = displayed;
                if(itemToCreate && itemToCreate.gripModel)
                {
                    heldModel=Instantiate(itemToCreate.model).transform;
                    heldModel.name="Equipped • "+itemToCreate.displayName;
                    glove=Instantiate(itemToCreate.gripModel).transform;
                    glove.name="Right grip • "+itemToCreate.displayName;
                }
            }
            var item = displayed;
            bool showing = item && equipPose > .001f;
            if (heldModel) heldModel.gameObject.SetActive(showing);
            if (glove) glove.gameObject.SetActive(showing);
            if(bodyWithoutHand) visual.body.sharedMesh=showing ? bodyWithoutHand : bodyWithHand;
            if(sleeve) sleeve.gameObject.SetActive(showing && visual.IsFirstPerson);
            if(!showing || !heldModel || !glove || !hand) return;

            float viewScale=visual.IsFirstPerson ? .76f : 1f;
            float scale=item.heldScale*viewScale;
            float handScale=item.gloveScale*viewScale;
            Quaternion viewRotation = visual.IsFirstPerson ? visual.view.transform.rotation : transform.rotation;
            Quaternion rotation = viewRotation * Quaternion.Euler(item.heldEuler);
            float swing = item.canMineIron && Time.time < miningSwingUntil
                ? Mathf.Sin(Mathf.PI * (miningSwingUntil - Time.time) / miningSwingDuration)
                : 0f;
            if (swing > 0f)
                rotation = Quaternion.AngleAxis(item.supplyItem == SupplyItemId.Drill ? Mathf.Sin(Time.time * 94) * 1.5f : 44f * swing, viewRotation * Vector3.right) * rotation;
            float lowered = 1 - Mathf.SmoothStep(0, 1, equipPose);
            if (visual.IsFirstPerson)
                rotation = Quaternion.AngleAxis(lowered * 18, viewRotation * Vector3.right) * rotation;
            var axis=rotation*item.gripAxis.normalized;
            var palmForward=Vector3.ProjectOnPlane(rotation*item.palmDirection,axis).normalized;
            if(palmForward.sqrMagnitude<.01f) palmForward=rotation*Vector3.right;
            Quaternion gripRotation=Quaternion.LookRotation(palmForward,axis);
            Vector3 gripPosition;
            if(visual.IsFirstPerson)
            {
                Vector3 swingReach = new Vector3(-.12f, -.045f, .12f) * swing;
                gripPosition = visual.view.transform.TransformPoint(item.viewPosition + swingReach + new Vector3(0, -.9f, -.08f) * lowered);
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
                var camera = visual.view.transform;
                var wristInView = camera.InverseTransformPoint(wrist);
                var end = camera.TransformPoint(new Vector3(
                    Mathf.Max(.49f, wristInView.x + .11f),
                    Mathf.Min(-.46f, wristInView.y - .15f),
                    Mathf.Max(.14f, wristInView.z - .27f)));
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
            float[] radii={.049f,.060f,.080f,.100f,.110f,.108f,.104f};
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
