using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

namespace MissionMoon
{
    public sealed class MoonCrashDirector : MonoBehaviour
    {
        public Transform ship, visual, cockpit, cockpitLook, spawn, exitPoint;
        public Camera view;
        public CharacterController player;
        public AnimationClip hatchClip;
        public ParticleSystem dust, thruster;
        public Light warningLight, engineLight;
        public AudioSource engineAudio, alarmAudio, impactAudio;
        public UnityEngine.UI.Image fade;
        public TextMeshProUGUI subtitle, status, hint, chapter;
        public GameObject bars;
        public float Elapsed { get; private set; }
        public bool InControl { get; private set; }
        public bool HatchOpen { get; private set; }
        public bool HasImpacted { get; private set; }
        float hatch, pitch, yaw, verticalSpeed;
        bool captured;
        Vector3 landing = new Vector3(0, -.15f, 0);
        Keyboard Keys => Keyboard.current;
        void Start() { Application.runInBackground = true; RestartIntro(); }
        public void RestartIntro()
        {
            Elapsed = 0; InControl = false; HasImpacted = false; HatchOpen = false; hatch = 0;
            player.enabled = false; view.transform.SetParent(null); bars.SetActive(true);
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            thruster.Play(); engineAudio.Play(); alarmAudio.Play();
            Capture(false); Evaluate(0);
        }
        public void Seek(float seconds)
        {
            if (InControl) { InControl = false; player.enabled = false; view.transform.SetParent(null); bars.SetActive(true); }
            Elapsed = Mathf.Clamp(seconds, 0, 18); Evaluate(Elapsed);
        }
        public void SetHatch(bool open) { HatchOpen = open; }
        void Update()
        {
            if (Keys != null && Keys.rKey.wasPressedThisFrame) { RestartIntro(); return; }
            if (!InControl)
            {
                if (Keys != null && Keys.spaceKey.wasPressedThisFrame) Elapsed = 17.9f;
                Elapsed = Mathf.Min(18, Elapsed + Time.deltaTime); Evaluate(Elapsed);
                if (Elapsed >= 18) BeginControl();
            }
            else PlayerUpdate();
        }
        void LateUpdate()
        {
            hatch = Mathf.MoveTowards(hatch, HatchOpen && InControl ? 1 : 0, Time.deltaTime / 2.8f);
            if (hatchClip) hatchClip.SampleAnimation(visual.gameObject, Mathf.Lerp(104f / 25f, 0, hatch));
        }
        public void Evaluate(float t)
        {
            // Three shots, one continuous trajectory. Impact at 10 seconds.
            if (t < 8.5f)
            {
                float u = t / 8.5f;
                ship.position = Vector3.Lerp(new Vector3(-70, 75, 150), new Vector3(-8, 10, 32), u);
                ship.rotation = Quaternion.Euler(10 + 4 * Mathf.Sin(t * 1.5f), 180, 8 * Mathf.Sin(t * 2.2f));
            }
            else if (t < 10)
            {
                float u = (t - 8.5f) / 1.5f;
                ship.position = Vector3.Lerp(new Vector3(-8, 10, 32), new Vector3(0, -.02f, 14), u);
                ship.rotation = Quaternion.Euler(Mathf.Lerp(14, 0, u), 180, Mathf.Lerp(6, 0, u));
            }
            else
            {
                float u = Mathf.Clamp01((t - 10) / 2);
                ship.position = Vector3.Lerp(new Vector3(0, -.02f, 14), landing, 1 - (1-u)*(1-u));
                float bounce = Mathf.Exp(-(t-10)*3) * Mathf.Sin((t-10)*17);
                ship.position += Vector3.up * Mathf.Abs(bounce) * .22f;
                ship.rotation = Quaternion.Euler(bounce * 2.5f, 180, bounce * 3);
                if (!HasImpacted) { HasImpacted = true; dust.transform.position = new Vector3(0,.12f,14); dust.Play(); impactAudio.Play(); }
            }
            Vector3 cameraPosition, target;
            float shake = t < 10 ? .055f : Mathf.Exp(-(t-10)*2.4f)*.22f;
            if (t < 3.2f)
            { cameraPosition = cockpit.position; target = cockpitLook.position + Vector3.down * 8; view.fieldOfView = 68; }
            else if (t < 8.2f)
            { cameraPosition = ship.position + new Vector3(20, 9, -26); target = ship.position + Vector3.up*2; view.fieldOfView = 48; }
            else if (t < 12.5f)
            { cameraPosition = new Vector3(17, 4.8f, -15); target = ship.position + Vector3.up*2.4f; view.fieldOfView = 52; }
            else
            { cameraPosition = cockpit.position; target = cockpitLook.position; view.fieldOfView = 68; shake = t<15 ? 0 : .008f; }
            view.transform.position = cameraPosition + new Vector3(Mathf.Sin(t*49), Mathf.Sin(t*37), 0)*shake;
            view.transform.rotation = Quaternion.LookRotation(target - view.transform.position, Vector3.up);
            warningLight.intensity = t < 10 ? (Mathf.Sin(t*9)>0 ? 5 : .3f) : 1.1f;
            engineLight.intensity = t < 10 ? 8 + 4*Mathf.Sin(t*28) : 0;
            if (t>=10 && thruster.isPlaying) thruster.Stop();
            engineAudio.volume = t<10 ? .22f+.18f*(t/10) : Mathf.Lerp(.25f,0,(t-10)/1.5f);
            alarmAudio.volume = t<10 ? .2f : Mathf.Lerp(.15f,0,(t-10)/1.4f);
            float darkness = t<12.5f ? 0 : t<13.5f ? t-12.5f : t<14.6f ? 1 : 1-Mathf.Clamp01((t-14.6f)/2.0f);
            fade.color = new Color(0,0,0,Mathf.Clamp01(darkness));
            chapter.text = t<10 ? "МИССИЯ ЛУНА  /  АВАРИЙНОЕ СНИЖЕНИЕ" : "МИССИЯ ЛУНА  /  ПОВЕРХНОСТЬ";
            status.text = t<10 ? "ТЯГА НЕСТАБИЛЬНА    •    ПОТЕРЯ ВЫСОТЫ" : "ДВИГАТЕЛЬ ОТКЛЮЧЁН    •    СВЯЗЬ ПОТЕРЯНА";
            subtitle.text = t<3.2f ? "Отказ основного двигателя. Приготовиться к удару." : t<8.2f ? "Резервная тяга. Держим корпус над поверхностью." : t<10 ? "Контакт через три… два…" : t<12.5f ? "" : t<15 ? "" : "Корпус герметичен. Резерв кислорода ограничен.";
            hint.text = "ПРОБЕЛ — ПРОПУСТИТЬ";
        }
        void BeginControl()
        {
            InControl = true; ship.position = landing; ship.rotation = Quaternion.Euler(0,180,0);
            player.transform.position = spawn.position + Vector3.up*.03f;
            yaw = Quaternion.LookRotation(cockpitLook.position-cockpit.position,Vector3.up).eulerAngles.y; pitch = 0;
            player.transform.rotation = Quaternion.Euler(0,yaw,0); view.transform.SetParent(player.transform);
            view.transform.localPosition = Vector3.up*1.53f; view.transform.localRotation = Quaternion.identity;
            player.enabled = true; bars.SetActive(false); fade.color = Color.clear; subtitle.text = "";
            chapter.text = "01  /  ПОСЛЕ ПОСАДКИ"; Capture(true);
        }
        void Capture(bool on) { captured = on; Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !on; }
        void PlayerUpdate()
        {
            if (Keys != null && Keys.escapeKey.wasPressedThisFrame) Capture(false);
            if (!captured && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) Capture(true);
            if (captured && Mouse.current != null)
            {
                Vector2 delta = Mouse.current.delta.ReadValue(); yaw += delta.x*.095f; pitch = Mathf.Clamp(pitch-delta.y*.095f,-80,80);
                player.transform.rotation = Quaternion.Euler(0,yaw,0); view.transform.localRotation = Quaternion.Euler(pitch,0,0);
            }
            Vector2 input = Vector2.zero;
            if (Keys != null && captured) input = new Vector2((Keys.dKey.isPressed?1:0)-(Keys.aKey.isPressed?1:0),(Keys.wKey.isPressed?1:0)-(Keys.sKey.isPressed?1:0));
            input = Vector2.ClampMagnitude(input,1);
            if (player.isGrounded && verticalSpeed<0) verticalSpeed=-1;
            verticalSpeed -= 1.62f*Time.deltaTime;
            Vector3 movement = (player.transform.right*input.x + player.transform.forward*input.y)*2.2f;
            player.Move((movement+Vector3.up*verticalSpeed)*Time.deltaTime);
            bool nearDoor = Vector3.Distance(player.transform.position,exitPoint.position)<7;
            if (nearDoor && Keys!=null && Keys.fKey.wasPressedThisFrame) HatchOpen = !HatchOpen;
            hint.text = "WASD — ДВИЖЕНИЕ    МЫШЬ — ОБЗОР" + (nearDoor ? (HatchOpen?"    F — ЗАКРЫТЬ ЛЮК":"    F — ОТКРЫТЬ ЛЮК") : "") + "    R — ПОВТОРИТЬ";
            status.text = HatchOpen ? "ЛЮК ОТКРЫТ    •    ОСМОТРИТЕ МЕСТО ПОСАДКИ" : "КОРПУС ГЕРМЕТИЧЕН    •    ОСМОТРИТЕ КОРАБЛЬ";
            if (player.transform.position.y < -20) { player.enabled=false;player.transform.position=spawn.position+Vector3.up*.1f;player.enabled=true;verticalSpeed=0; }
        }
        void OnDisable() { Cursor.lockState=CursorLockMode.None;Cursor.visible=true; }
    }
}
