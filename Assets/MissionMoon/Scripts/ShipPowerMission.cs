using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MissionMoon
{
    public sealed class ShipPowerMission : MonoBehaviour
    {
        public GameObject loosePanel, installedPanel, panelGhost, cable;
        public Transform panelSocket, pilotSeat;
        public TextMeshPro powerDisplay, oxygenDisplay, engineDisplay;
        public Renderer powerLamp;
        public bool Carrying { get; private set; }
        public bool PanelInstalled { get; private set; }
        public bool Powered => PanelInstalled && solarDevice && solarDevice.Generation > .01f;
        PowerDevice solarDevice;
        public bool PilotSeated { get; private set; }
        public bool EngineChecked { get; private set; }
        public bool MethaneFueled { get; private set; }
        public bool FinalSystemsChecked { get; private set; }
        internal void RestoreCheckpoint(bool carrying, bool installed, bool fueled, bool checkedSystems, Vector3 position, Quaternion rotation,
            Vector3 loosePosition, Quaternion looseRotation)
        {
            Carrying = carrying; PanelInstalled = installed; MethaneFueled = fueled; FinalSystemsChecked = checkedSystems;
            installedPanel.transform.SetPositionAndRotation(position, rotation);
            loosePanel.transform.SetPositionAndRotation(loosePosition, looseRotation);
            loosePanel.SetActive(!carrying && !installed); installedPanel.SetActive(installed);
            panelGhost.SetActive(false); cable.SetActive(false);
        }
        float yaw, pitch, messageUntil;
        string message;
        float panelPickupHold;
        Vector3 panelStart;
        MoonCrashDirector director;
        MaterialPropertyBlock lightState;

        void Awake()
        {
            director = GetComponent<MoonCrashDirector>();
            panelStart = installedPanel.transform.position;
            solarDevice = installedPanel.GetComponent<PowerDevice>();
            if (!installedPanel.GetComponent<SolarPanelTracker>()) installedPanel.AddComponent<SolarPanelTracker>();
            if (cable) cable.SetActive(false);
            lightState = new MaterialPropertyBlock();
        }

        public void ResetMission()
        {
            if (PilotSeated) LeavePilot();
            Carrying = PanelInstalled = EngineChecked = false;
            MethaneFueled = false;
            FinalSystemsChecked = false;
            installedPanel.transform.position = panelStart;
            loosePanel.SetActive(true);
            installedPanel.SetActive(false);
            panelGhost.SetActive(false);
            cable.SetActive(false);
            messageUntil = 0;
        }

        public Transform NavigationTarget => PanelInstalled ? null : Carrying ? panelSocket : loosePanel.transform;
        public string Goal => director && director.crashStates && director.crashStates.AllRepaired ? "Корабль восстановлен" : PanelInstalled && !Powered ?
            (LunarDayNight.Instance && LunarDayNight.Instance.SunVisibility < .01f ? "Затмение · солнечная выработка остановлена" : "Панель в тени · перенеси её на свет") : !Powered ? (Carrying ? "Установи панель на свободную площадку" : "Забери солнечную панель в дальнем кратере") :
            EngineChecked ? "Почини корабль молотком · " + (director.crashStates ? director.crashStates.RepairCount : 0) + "/5" : "Сядь в кресло пилота и проверь запуск";
        public bool NearPilot(Vector3 position)
        {
            var offset = position - pilotSeat.position;
            return Vector3.ProjectOnPlane(offset, Vector3.up).sqrMagnitude < .8f * .8f &&
                Mathf.Abs(offset.y) < 1.8f;
        }

        public void EnterPilot()
        {
            if (PilotSeated) return;
            PilotSeated = true;
            Vector3 direction = pilotSeat.InverseTransformDirection(powerDisplay.transform.parent.position - PilotEyePosition);
            yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg * .7f;
            pitch = Mathf.Atan2(-direction.y, new Vector2(direction.x, direction.z).magnitude) * Mathf.Rad2Deg;
            var rig = director.player.GetComponent<FirstPersonPlayer>();
            rig.GetComponent<AstronautPlayerVisual>().SitInRover(pilotSeat);
            director.player.enabled = false;
        }

        public void LeavePilot()
        {
            if (!PilotSeated) return;
            PilotSeated = false;
            var rig = director.player.GetComponent<FirstPersonPlayer>();
            rig.GetComponent<AstronautPlayerVisual>().StandFromRover();
            rig.Teleport(director.spawn.position + Vector3.up*.08f);
            director.player.enabled = true;
            rig.Begin((director.cockpitLook.position - director.cockpit.position).normalized);
            director.view.transform.localRotation = Quaternion.identity;
            director.view.transform.localPosition = Vector3.zero;
        }

        Vector3 PilotEyePosition => pilotSeat.position + pilotSeat.up * .78f + pilotSeat.forward * .12f;

        public void ViewPilot(Camera camera)
        {
            var visual = director.player.GetComponent<AstronautPlayerVisual>();
            visual.AlignRoverSeat(pilotSeat);
            visual.body.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            camera.transform.SetPositionAndRotation(PilotEyePosition,
                pilotSeat.rotation * Quaternion.Euler(pitch,yaw,0));
        }

        public string Interact(Vector3 reach, bool insideCabin, bool interact, Keyboard keys)
        {
            if (PilotSeated)
            {
                if (keys != null && Mouse.current != null)
                {
                    var delta = Mouse.current.delta.ReadValue();
                    yaw = Mathf.Clamp(yaw+delta.x*.095f,-85,85);
                    pitch = Mathf.Clamp(pitch-delta.y*.095f,-55,55);
                }
                if (interact) AttemptStart();
                return Time.time < messageUntil ? message :
                    Vector3.Dot(director.view.transform.forward, pilotSeat.forward) > .7f ?
                    (FinalSystemsChecked ? "E — ЗАПУСК КОРАБЛЯ" : "E — ПРОВЕРИТЬ СИСТЕМЫ") : "E — ВСТАТЬ";
            }
            if (Carrying)
            {
                var economy = GetComponent<LunarEconomy>();
                PlacedSupply support = null;
                if (economy)
                    foreach (var hit in Physics.RaycastAll(economy.View.transform.position, economy.View.transform.forward, 4,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    {
                        var candidate = hit.collider.GetComponentInParent<PlacedSupply>();
                        if (candidate && candidate.kind == SupplyItemId.Platform &&
                            (!support || Vector3.Distance(reach, candidate.transform.position) < Vector3.Distance(reach, support.transform.position)))
                            support = candidate;
                    }
                if (!support || support.kind != SupplyItemId.Platform)
                    return "";
                if (interact)
                {
                    var renderers = installedPanel.GetComponentsInChildren<Renderer>(true);
                    var bounds = new Bounds(installedPanel.transform.position, Vector3.zero);
                    bool first = true;
                    foreach (var renderer in renderers)
                    {
                        if (renderer.GetComponentInParent<PowerPort>()) continue;
                        if (first) { bounds = renderer.bounds; first = false; }
                        else bounds.Encapsulate(renderer.bounds);
                    }
                    installedPanel.transform.position += support.Surface -
                        new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) + Vector3.up * .025f;
                    Carrying = false;
                    PanelInstalled = true;
                    installedPanel.SetActive(true);
                    panelGhost.SetActive(false);
                    cable.SetActive(false);
                }
                return PanelInstalled ? "ПАНЕЛЬ УСТАНОВЛЕНА" : "E — УСТАНОВИТЬ НА ПЛОЩАДКУ";
            }
            if (PanelInstalled && Vector3.Distance(reach, installedPanel.transform.position) < 3f)
            {
                var economy = GetComponent<LunarEconomy>();
                bool aimed = economy && economy.TryAim(4, out var panelHit) &&
                    panelHit.transform.IsChildOf(installedPanel.transform) && !panelHit.collider.GetComponentInParent<PowerPort>();
                if (!aimed) { panelPickupHold = 0; return ""; }
                panelPickupHold = keys != null && keys.eKey.isPressed ? panelPickupHold + Time.deltaTime : 0;
                if (panelPickupHold >= 1f)
                {
                    panelPickupHold = 0;
                    installedPanel.SetActive(false);
                    cable.SetActive(false);
                    PanelInstalled = false;
                    Carrying = true;
                    panelGhost.SetActive(false);
                }
                return "E — УДЕРЖИВАТЬ ДЛЯ ПЕРЕНОСА · " + (panelPickupHold * 100).ToString("0") + "%";
            }
            panelPickupHold = 0;
            if (!PanelInstalled && !Carrying && Vector3.Distance(reach,loosePanel.transform.position)<2.6f)
            {
                if (interact)
                {
                    Carrying = true;
                    loosePanel.SetActive(false);
                    panelGhost.SetActive(false);
                }
                return Carrying ? "" : "E — ЗАБРАТЬ СОЛНЕЧНУЮ ПАНЕЛЬ";
            }
            if (director.airFilterMission && director.airFilterMission.CanInstallAt(reach, insideCabin)) return "";
            return insideCabin && NearPilot(reach) ? "E — СЕСТЬ В КРЕСЛО ПИЛОТА" : "";
        }

        public void AttemptStart()
        {
            messageUntil = Time.time + 3;
            if (!director.airFilterMission.Installed) message = "ОТКАЗ · ВОССТАНОВИ ПОДАЧУ ВОЗДУХА";
            else if (!Powered) message = "ОТКАЗ · ПОДКЛЮЧИ СОЛНЕЧНУЮ ПАНЕЛЬ";
            else if (director.HatchOpen) message = "ЗАКРОЙ ЛЮК ПЕРЕД ПРОВЕРКОЙ";
            else if (director.crashStates && director.crashStates.AllRepaired && !MethaneFueled) message = "ОТКАЗ · ЗАПРАВЬ КОРАБЛЬ МЕТАНОМ";
            else if (director.crashStates && director.crashStates.AllRepaired &&
                (!director.player.GetComponent<OxygenReserve>().Pressurized ||
                 director.player.GetComponent<OxygenReserve>().Amount < director.player.GetComponent<OxygenReserve>().capacity * .99f))
                message = "ДОЖДИСЬ ПОПОЛНЕНИЯ КИСЛОРОДА В КАБИНЕ";
            else
            {
                if (FinalSystemsChecked)
                {
                    var departure = GetComponent<ShipDeparture>();
                    if (!departure) departure = gameObject.AddComponent<ShipDeparture>();
                    if (departure.TryBegin()) return;
                }
                EngineChecked = true;
                if (director.crashStates && director.crashStates.AllRepaired && MethaneFueled) FinalSystemsChecked = true;
                message = director.crashStates && director.crashStates.AllRepaired ?
                    "СИСТЕМЫ ГОТОВЫ · E — ЗАПУСК КОРАБЛЯ" : "ПИТАНИЕ ЕСТЬ · ПОВРЕЖДЁН КОНТУР ДВИГАТЕЛЯ";
            }
        }

        public bool TryFuel(CarryableItem tank)
        {
            if (MethaneFueled || !tank || tank.supplyItem != SupplyItemId.MethaneTank || tank.charge < .999f) return false;
            tank.SetCharge(0);
            MethaneFueled = true;
            GameAudio.Play(AudioCue.Use);
            EngineChecked = false;
            return true;
        }

        public void ReturnPanel()
        {
            if (!Carrying) return;
            Carrying = false;
            loosePanel.SetActive(true);
            panelGhost.SetActive(false);
        }

        public bool DropPanel(Transform eye)
        {
            if (!Carrying || !eye) return false;
            Vector3 forward = Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < .01f) forward = director.player.transform.forward;
            Vector3 point = director.player.transform.position + forward * 2.2f;
            if (Physics.Raycast(eye.position, forward, out var wall, 2.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                point = wall.point - forward * .8f;
            if (!Physics.Raycast(point + Vector3.up * 2, Vector3.down, out var ground, 12,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            loosePanel.SetActive(true);
            loosePanel.transform.position = ground.point + Vector3.up * .05f;
            var bounds = new Bounds(); bool first = true;
            foreach (var renderer in loosePanel.GetComponentsInChildren<Renderer>())
            { if (first) { bounds = renderer.bounds; first = false; } else bounds.Encapsulate(renderer.bounds); }
            if (!first) loosePanel.transform.position += Vector3.up * (ground.point.y + .05f - bounds.min.y);
            Carrying = false;
            return true;
        }

        void Update()
        {
            if (!director) return;
            powerDisplay.text = Powered ? "СЕТЬ ВКЛ. · " + solarDevice.Generation.ToString("0.0") : PanelInstalled ? "НЕТ ГЕНЕРАЦИИ" : "НЕТ СЕТИ";
            oxygenDisplay.text = director.airFilterMission.Installed ? "ФИЛЬТР В НОРМЕ" : "НЕТ ФИЛЬТРА";
            engineDisplay.text = director.crashStates && director.crashStates.AllRepaired ? "ДВИГАТЕЛЬ ИСПРАВЕН" : EngineChecked ? "НУЖЕН РЕМОНТ" : Powered ? "К ПРОВЕРКЕ" : "ОЖИДАНИЕ";
            powerDisplay.color = Powered ? new Color(.27f,1,.60f) : new Color(1,.58f,.20f);
            oxygenDisplay.color = director.airFilterMission.Installed ? new Color(.27f,1,.60f) : new Color(1,.58f,.20f);
            powerLamp.GetPropertyBlock(lightState);
            var color = Powered ? new Color(.12f,.9f,.34f) : new Color(.9f,.24f,.035f);
            lightState.SetColor("_BaseColor",color);
            lightState.SetColor("_EmissionColor",color*2);
            powerLamp.SetPropertyBlock(lightState);
        }
    }
}
