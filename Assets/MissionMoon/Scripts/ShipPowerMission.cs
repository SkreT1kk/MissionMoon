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
        public bool Powered { get; private set; }
        public bool PilotSeated { get; private set; }
        public bool EngineChecked { get; private set; }
        float yaw, pitch, messageUntil;
        string message;
        MoonCrashDirector director;
        MaterialPropertyBlock lightState;

        void Awake()
        {
            director = GetComponent<MoonCrashDirector>();
            lightState = new MaterialPropertyBlock();
        }

        public void ResetMission()
        {
            if (PilotSeated) LeavePilot();
            Carrying = Powered = EngineChecked = false;
            loosePanel.SetActive(true);
            installedPanel.SetActive(false);
            panelGhost.SetActive(false);
            cable.SetActive(false);
            messageUntil = 0;
        }

        public Transform NavigationTarget => Powered ? null : Carrying ? panelSocket : loosePanel.transform;
        public string Goal => !Powered ? (Carrying ? "Установи панель у капсулы и подключи кабель" : "Забери солнечную панель в дальнем кратере") :
            EngineChecked ? "Осмотри повреждённый двигатель снаружи" : "Сядь в кресло пилота и проверь запуск";
        public bool NearPilot(Vector3 position) => Vector3.Distance(position,pilotSeat.position) < 2.1f;

        public void EnterPilot()
        {
            if (PilotSeated) return;
            PilotSeated = true;
            yaw = 0;
            pitch = 14;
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

        public void ViewPilot(Camera camera)
        {
            var visual = director.player.GetComponent<AstronautPlayerVisual>();
            visual.AlignRoverSeat(pilotSeat);
            visual.body.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            camera.transform.SetPositionAndRotation(pilotSeat.position + pilotSeat.up*.78f + pilotSeat.forward*.12f,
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
                return Time.time < messageUntil ? message : "E — ПРОВЕРИТЬ ЗАПУСК    G — ВСТАТЬ";
            }
            if (Carrying && Vector3.Distance(reach,panelSocket.position)<2.5f)
            {
                if (interact)
                {
                    Carrying = false;
                    Powered = true;
                    installedPanel.SetActive(true);
                    panelGhost.SetActive(false);
                    cable.SetActive(true);
                }
                return Powered ? "ПИТАНИЕ ПОДКЛЮЧЕНО" : "E — УСТАНОВИТЬ ПАНЕЛЬ И ПОДКЛЮЧИТЬ КАБЕЛЬ";
            }
            if (!Powered && !Carrying && Vector3.Distance(reach,loosePanel.transform.position)<2.6f)
            {
                if (interact)
                {
                    Carrying = true;
                    loosePanel.SetActive(false);
                    panelGhost.SetActive(true);
                }
                return Carrying ? "ПАНЕЛЬ В ИНВЕНТАРЕ · ВЕРНИСЬ К КАПСУЛЕ" : "E — ЗАБРАТЬ СОЛНЕЧНУЮ ПАНЕЛЬ";
            }
            return insideCabin && NearPilot(reach) ? "G — СЕСТЬ В КРЕСЛО ПИЛОТА" : "";
        }

        public void AttemptStart()
        {
            messageUntil = Time.time + 3;
            if (!director.airFilterMission.Installed) message = "ОТКАЗ · ВОССТАНОВИ ПОДАЧУ ВОЗДУХА";
            else if (!Powered) message = "ОТКАЗ · ПОДКЛЮЧИ СОЛНЕЧНУЮ ПАНЕЛЬ";
            else if (director.HatchOpen) message = "ЗАКРОЙ ЛЮК ПЕРЕД ПРОВЕРКОЙ";
            else
            {
                EngineChecked = true;
                message = "ПИТАНИЕ ЕСТЬ · ПОВРЕЖДЁН КОНТУР ДВИГАТЕЛЯ";
            }
        }

        public void ReturnPanel()
        {
            if (!Carrying) return;
            Carrying = false;
            loosePanel.SetActive(true);
            panelGhost.SetActive(false);
        }

        void Update()
        {
            if (!director) return;
            powerDisplay.text = Powered ? "POWER / ONLINE\nSOLAR ARRAY CONNECTED" : "POWER / OFFLINE\nCONNECT SOLAR ARRAY";
            oxygenDisplay.text = director.airFilterMission.Installed ? "O2 / FILTER ONLINE" : "O2 / FILTER MISSING";
            engineDisplay.text = EngineChecked ? "ENGINE / SERVICE REQUIRED" : Powered ? "ENGINE / READY TO TEST" : "ENGINE / NO POWER";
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
