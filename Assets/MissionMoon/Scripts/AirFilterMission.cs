using UnityEngine;

namespace MissionMoon
{
    public sealed class AirFilterMission : MonoBehaviour
    {
        public GameObject recoveryFilter;
        public Transform socket;
        public GameObject installedFilter;
        public GameObject installZone;
        public Transform jammedPoint, landingPoint;
        public Collider jetTarget;
        public float interactionRange = 1.8f;

        public bool Carrying { get; private set; }
        public bool Installed { get; private set; }
        internal void RestoreCheckpoint(bool carrying, bool installed, Vector3 position, Quaternion rotation)
        {
            Carrying = carrying; Installed = installed; trap = TrapState.Free;
            recoveryFilter.transform.SetPositionAndRotation(position, rotation);
            recoveryFilter.SetActive(!carrying && !installed);
            installedFilter.SetActive(installed);
            if (jetTarget) jetTarget.enabled = false;
            if (filterSolid) filterSolid.enabled = !carrying && !installed;
            if (installZone) installZone.SetActive(false);
        }
        Light installLight;
        Renderer[] installGhost;
        MaterialPropertyBlock installGlow;
        float blinkElapsed;
        enum TrapState { Jammed, Falling, Free }
        TrapState trap;
        const float ReleaseTime = .40f;
        readonly RaycastHit[] jetObstructions = new RaycastHit[16];
        float pushTime;
        const float LunarGravity = 1.62f;
        Rigidbody filterBody;
        BoxCollider filterSolid;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        void Awake()
        {
            if (jetTarget && recoveryFilter)
            {
                filterBody = recoveryFilter.AddComponent<Rigidbody>();
                filterBody.isKinematic = true;
                filterBody.useGravity = false;
                filterBody.interpolation = RigidbodyInterpolation.Interpolate;
                filterSolid = recoveryFilter.AddComponent<BoxCollider>();
                filterSolid.size = new Vector3(.54f,.39f,.38f);
                filterSolid.enabled = false;
            }
            if (!installZone) return;
            installLight = installZone.GetComponentInChildren<Light>(true);
            installGhost = installZone.GetComponentsInChildren<Renderer>(true);
            installGlow = new MaterialPropertyBlock();
        }

        void Update()
        {

            if (!Carrying || !installLight) return;
            blinkElapsed += Time.deltaTime;
            float pulse = .5f + .5f * Mathf.Cos(blinkElapsed * Mathf.PI * 2 / .9f);
            installLight.intensity = Mathf.Lerp(.22f,.85f,pulse);
            foreach (var edge in installGhost)
            {
                edge.GetPropertyBlock(installGlow);
                installGlow.SetColor(BaseColor,new Color(.14f,1,.38f,Mathf.Lerp(.28f,.53f,pulse)));
                edge.SetPropertyBlock(installGlow);
            }
        }

        public string HudStep(bool hatchOpen)
        {
            if (Installed) return hatchOpen ? "Закрой люк для пополнения" : "Подача воздуха восстановлена";
            if (Carrying) return "Установи фильтр в кабине";
            if (trap == TrapState.Falling) return "Дождись падения фильтра";
            return trap == TrapState.Jammed ? "Освободи фильтр из камней за кратером" : "Подбери запасной фильтр";
        }

        public void ResetMission()
        {
            Carrying = Installed = false;
            trap = jammedPoint && landingPoint && jetTarget ? TrapState.Jammed : TrapState.Free;
            pushTime = 0;
            if (filterBody)
            {
                if (!filterBody.isKinematic)
                {
                    filterBody.linearVelocity = Vector3.zero;
                    filterBody.angularVelocity = Vector3.zero;
                }
                filterBody.isKinematic = true;
                filterSolid.enabled = false;
            }
            if (trap == TrapState.Jammed)
                recoveryFilter.transform.SetPositionAndRotation(jammedPoint.position,jammedPoint.rotation);
            if (jetTarget) jetTarget.enabled = trap == TrapState.Jammed;
            recoveryFilter.SetActive(true);
            installedFilter.SetActive(false);
            if (installZone) installZone.SetActive(false);
        }

        public bool TryPushWithJet(Vector3 origin, Vector3 direction, Collider source, float deltaTime)
        {
            if (trap != TrapState.Jammed || deltaTime <= 0) return false;
            var toFilter = jetTarget.bounds.center-origin;
            float distance = toFilter.magnitude;
            if (distance > 6f || distance < .001f || Vector3.Dot(direction,toFilter/distance) < .94f)
                return false;

            int hits = Physics.RaycastNonAlloc(origin,toFilter/distance,jetObstructions,distance,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                if (jetObstructions[i].collider != source) return false;
            }

            var outward = direction.normalized;
            pushTime += deltaTime;
            recoveryFilter.transform.position = jammedPoint.position+outward*(.18f*Mathf.Clamp01(pushTime/ReleaseTime));
            if (pushTime >= ReleaseTime)
            {
                trap = TrapState.Falling;
                jetTarget.enabled = false;
                filterSolid.enabled = true;
                recoveryFilter.transform.position = jammedPoint.position + outward*.82f;
                Physics.SyncTransforms();
                filterBody.isKinematic = false;
                filterBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                filterBody.linearVelocity = outward*2.4f + Vector3.up*.36f;
                filterBody.angularVelocity = Vector3.Cross(Vector3.up,outward)*1.8f;
            }
            return true;
        }

        void FixedUpdate()
        {
            if (!filterBody || filterBody.isKinematic || !recoveryFilter.activeInHierarchy) return;
            if (filterBody.IsSleeping())
            {
                if (trap == TrapState.Falling) trap = TrapState.Free;
                return;
            }
            if (trap == TrapState.Falling && filterBody.linearVelocity.sqrMagnitude < .015f &&
                filterBody.angularVelocity.sqrMagnitude < .09f &&
                Physics.Raycast(filterSolid.bounds.center,Vector3.down,filterSolid.bounds.extents.y+.08f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                trap = TrapState.Free;

            filterBody.AddForce(Vector3.down*LunarGravity,ForceMode.Acceleration);
        }

        public void ReturnCarriedFilter()
        {
            if (!Carrying) return;
            Carrying = false;
            recoveryFilter.SetActive(true);
            if (installZone) installZone.SetActive(false);
        }

        public bool CanInstallAt(Vector3 reach, bool insideCabin) =>
            Carrying && !Installed && insideCabin && Vector3.Distance(reach, socket.position) <= interactionRange;

        public string UpdateInteraction(Vector3 reach, bool insideCabin, bool interact)
        {
            if (Installed) return "";
            if (trap != TrapState.Free)
            {
                if (Vector3.Distance(reach,recoveryFilter.transform.position)>5) return "";
                return trap == TrapState.Jammed ? "    SHIFT — ВЫТОЛКНУТЬ ФИЛЬТР СТРУЁЙ" : "    ФИЛЬТР ПАДАЕТ";
            }
            if (Carrying)
            {
                if (!CanInstallAt(reach, insideCabin)) return "";
                if (!interact) return "    E — УСТАНОВИТЬ ФИЛЬТР";
                Carrying = false;
                Installed = true;
                installedFilter.SetActive(true);
                if (installZone) installZone.SetActive(false);
            }
            else if (Vector3.Distance(reach,recoveryFilter.transform.position)<=interactionRange)
            {
                if (!interact) return "    E — ВЗЯТЬ ФИЛЬТР";
                Carrying = true;
                blinkElapsed = 0;
                recoveryFilter.SetActive(false);
                if (installZone) installZone.SetActive(true);
            }
            return "";
        }
    }
}
