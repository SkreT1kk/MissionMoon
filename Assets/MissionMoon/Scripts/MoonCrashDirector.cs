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
        [SerializeField] ParticleSystem hatchPurge;
        public Light warningLight, engineLight;
        public AudioSource engineAudio, alarmAudio, impactAudio;
        public UnityEngine.UI.Image fade;
        public TextMeshProUGUI subtitle, status, hint, chapter;
        public GameObject bars;
        public ShipCrashStates crashStates;
        public AirFilterMission airFilterMission;
        [SerializeField] Bounds oxygenCabin = new Bounds(new Vector3(-.15f,3.2f,0),new Vector3(6.8f,3f,3.35f));
        OxygenReserve oxygen;
        LunarCargoRover rover;
        ShipPowerMission shipPower;
        RightHandInventory equipment;
        MissionHud hud;
        SupplyTablet tablet;
        ShipRepair shipRepair;
        LunarEconomy economy;
        SupplyPlacement placement;
        LunarPowerNetwork powerNetwork;
        MethaneMine mine;
        MissionCheckpoint checkpoint;
        internal bool PlayerFailed => suitOxygenDepleted;
        internal string FailureReason { get; private set; } = "Попытка завершена";
        internal void EnterDeparture()
        {
            ResetTablet();
            InControl = false;
            enabled = false;
            view.transform.SetParent(null, true);
            player.gameObject.SetActive(false);
            status.GetComponentInParent<Canvas>().enabled = false;
        }
        internal bool FirstPersonView => rover && rover.Riding ? rover.IsFirstPersonView :
            shipPower && shipPower.PilotSeated || player.GetComponent<AstronautPlayerVisual>().IsFirstPerson;
        internal bool[] CaptureMissionFlags() => new[] { airRestored, roverAtBase, panelRecovered, panelInstalledOnce,
            batteryCharged, drillPrepared, expeditionReady, reachedLake, methaneDelivered };
        internal void ResumeCheckpoint(bool[] flags)
        {
            Seek(18);
            BeginControl();
            if (flags != null && flags.Length == 9)
            {
                airRestored = flags[0]; roverAtBase = flags[1]; panelRecovered = flags[2]; panelInstalledOnce = flags[3];
                batteryCharged = flags[4]; drillPrepared = flags[5]; expeditionReady = flags[6]; reachedLake = flags[7]; methaneDelivered = flags[8];
            }
            HatchOpen = false; hatch = 0;
            player.GetComponent<FirstPersonPlayer>().ResetLegInjury();
            engineAudio.Stop(); alarmAudio.Stop(); impactAudio.Stop();
        }
        public int CurrentMissionNumber { get; private set; } = 1;
        bool airRestored, roverAtBase, panelRecovered, panelInstalledOnce;
        bool batteryCharged, drillPrepared, expeditionReady, reachedLake, methaneDelivered;
        float nextPlatformCheck;
        bool hasPlatform, hasFurnace, hasChargingStation, hasDrill, hasOxygenTank, oxygenTankFull, hasMethaneTank, hasHammer;
        CarryableItem drillFound;
        internal bool WiringInUse { get; private set; }
        internal bool PlacementInUse { get; private set; }
        internal bool TabletInUse { get; private set; }
        float oxygenReturnMessageUntil;
        bool suitOxygenDepleted;
        float hypoxia;
        Light suitAlarmLight;
        GameObject roverBurst;
        const float RescueSeconds = 10f;
        public float Elapsed { get; private set; }
        public bool InControl { get; private set; }
        public bool HatchOpen { get; private set; }
        public bool HasImpacted { get; private set; }
        float hatch;
        float introYaw, introPitch;
        bool captured;
        Vector3 landing = new Vector3(0, -.15f, 0);
        Quaternion landedRotation = LandedRotation;
        public static Quaternion LandedRotation => Quaternion.Euler(2.5f, 180, 14);
        Keyboard Keys => Keyboard.current;
        void Start()
        {
            player.GetComponent<FirstPersonPlayer>().CreateJumpMeter(hint.GetComponentInParent<Canvas>());
            if (!player.TryGetComponent(out oxygen)) oxygen = player.gameObject.AddComponent<OxygenReserve>();
            economy = GetComponent<LunarEconomy>();
            shipRepair = GetComponent<ShipRepair>();
            if (!shipRepair) shipRepair = gameObject.AddComponent<ShipRepair>();
            placement = player.GetComponent<SupplyPlacement>();
            powerNetwork = GetComponent<LunarPowerNetwork>();
            mine = FindAnyObjectByType<MethaneMine>();
            hud = MissionHud.Create(status);
            tablet = SupplyTablet.Create(view, status.font);
            rover = FindAnyObjectByType<LunarCargoRover>();
            shipPower = GetComponent<ShipPowerMission>();
            equipment = player.GetComponent<RightHandInventory>();
            Application.runInBackground = true;
            if (crashStates) crashStates.CaptureLandedGearPose();
            landing = ship.position;
            landedRotation = ship.rotation;
            RestartIntro();
            checkpoint = GetComponent<MissionCheckpoint>();
            if (!checkpoint) checkpoint = gameObject.AddComponent<MissionCheckpoint>();
            checkpoint.Initialize(this);
            if (!GetComponent<LunarMapBoundary>()) gameObject.AddComponent<LunarMapBoundary>();
        }
        public void FitLandingToGround()
        {
            if (!crashStates) return;
            ship.SetPositionAndRotation(Vector3.zero, LandedRotation);
            landedRotation = LandedRotation;
            crashStates.Apply(1, 1);
            float lowest = float.PositiveInfinity;
            foreach (var part in crashStates.parts)
                if (part.landingGear && part.renderer) lowest = Mathf.Min(lowest, part.renderer.bounds.min.y);
            if (!float.IsInfinity(lowest)) landing.y = .025f - lowest;
            ship.position = landing;
        }
        public void RestartIntro()
        {
            airRestored = roverAtBase = panelRecovered = panelInstalledOnce = false;
            batteryCharged = drillPrepared = expeditionReady = reachedLake = methaneDelivered = false;
            hasPlatform = hasFurnace = hasChargingStation = hasDrill = hasOxygenTank = hasMethaneTank = hasHammer = false;
            oxygenTankFull = false;
            drillFound = null;
            nextPlatformCheck = 0;
            if (crashStates) crashStates.ResetRepairs();
            if (shipRepair) shipRepair.Clear();
            if(roverBurst){roverBurst.SetActive(false);Destroy(roverBurst);roverBurst=null;}
            suitOxygenDepleted = false;
            hypoxia = 0;
            if (suitAlarmLight) suitAlarmLight.enabled = false;
            ResetTablet();
            if (rover)
            {
                rover.Exit(player,player.GetComponent<FirstPersonPlayer>(),view);
                rover.ResetDrive();
            }
            if (powerNetwork) powerNetwork.ResetState();
            if (mine) mine.ResetState();
            WiringInUse = false;
            if (shipPower) shipPower.ResetMission();
            if (placement) placement.Cancel();
            PlacementInUse = false;
            if (economy) economy.ResetState();
            if (equipment) equipment.ResetInventory();
            foreach (var rock in FindObjectsByType<LunarRock>(FindObjectsInactive.Include))
                rock.ResetMining();
            Elapsed = 0; InControl = false; HasImpacted = false; HatchOpen = false; hatch = 0;
            introYaw = introPitch = 0;
            player.GetComponent<FirstPersonPlayer>().ResetLegInjury();
            player.GetComponent<FirstPersonPlayer>().EndVisual();
            if (hud) hud.gameObject.SetActive(false);
            if (airFilterMission) airFilterMission.ResetMission();
            player.enabled = false; view.transform.SetParent(null); bars.SetActive(true);
            if (hatchPurge) hatchPurge.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            thruster.Play(); engineAudio.Play(); alarmAudio.Play();
            Capture(Application.isFocused); Evaluate(0);
            if (MissionIntroSequence.Running) { engineAudio.Stop(); alarmAudio.Stop(); impactAudio.Stop(); }
        }
        public void Seek(float seconds)
        {
            suitOxygenDepleted = false;
            hypoxia = 0;
            if (suitAlarmLight) suitAlarmLight.enabled = false;
            ResetTablet();
            if (InControl && shipPower && shipPower.PilotSeated) shipPower.LeavePilot();
            if (InControl && rover) rover.Exit(player,player.GetComponent<FirstPersonPlayer>(),view);
            if (rover && rover.Crashed) rover.ResetDrive();
            if (InControl) { InControl = false; player.GetComponent<FirstPersonPlayer>().EndVisual(); if (hud) hud.gameObject.SetActive(false); player.enabled = false; view.transform.SetParent(null); bars.SetActive(true); }
            Elapsed = Mathf.Clamp(seconds, 0, 18); Evaluate(Elapsed);
        }
        void ResetTablet()
        {
            TabletInUse = false;
            if (powerNetwork) powerNetwork.Cancel();
            WiringInUse = false;
            if (tablet) tablet.ResetView();
        }
        public void SetHatch(bool open) { HatchOpen = open; }
        internal void PrepareNarratedIntro()
        {
            enabled = false;
            engineAudio.Stop(); alarmAudio.Stop(); impactAudio.Stop();
            hatchClip.SampleAnimation(visual.gameObject, 104f / 25f);
        }
        internal void TickNarratedIntro(float seconds)
        {
            IntroLookUpdate();
            Elapsed = Mathf.Clamp(seconds, 0, 18);
            Evaluate(Elapsed);
            engineAudio.volume *= .55f;
            alarmAudio.volume *= .5f;
        }
        internal void FinishNarratedIntro() => ResumeCheckpoint(null);
        void Update()
        {
            if (PauseMenu.BlocksGameplayInput || suitOxygenDepleted) return;
            if (Application.isFocused && Keys != null && Keys.rKey.wasPressedThisFrame)
            { if (checkpoint) checkpoint.Recover(); else RestartIntro(); return; }
            if (!InControl)
            {
                IntroLookUpdate();
                if (Application.isFocused && Keys != null && Keys.spaceKey.wasPressedThisFrame) Elapsed = 17.9f;
                Elapsed = Mathf.Min(18, Elapsed + Time.deltaTime); Evaluate(Elapsed);
                if (Elapsed >= 18) BeginControl();
            }
            else PlayerUpdate();
        }
        void IntroLookUpdate()
        {
            if (!Application.isFocused) { if (captured) Capture(false); return; }
            if (Keys != null && Keys.escapeKey.wasPressedThisFrame) Capture(false);
            if (!captured && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) Capture(true);
            if (captured && Mouse.current != null) AddIntroLook(Mouse.current.delta.ReadValue());
        }
        public void AddIntroLook(Vector2 delta)
        {
            introYaw = Mathf.Repeat(introYaw + delta.x * .095f + 180, 360) - 180;
            introPitch = Mathf.Clamp(introPitch - delta.y * .095f, -65, 65);
        }
        void LateUpdate()
        {
            if (PauseMenu.IsPaused) return;
            UpdateHatch(Time.deltaTime);
            if (crashStates) crashStates.EvaluateIntro(InControl ? 18 : Elapsed);
            if (InControl && rover && rover.Riding) rover.PositionCamera(view);
            if (InControl && shipPower && shipPower.PilotSeated) shipPower.ViewPilot(view);
            if (InControl && view.transform.parent == player.GetComponent<FirstPersonPlayer>().eye &&
                !(rover && rover.Riding) && !(shipPower && shipPower.PilotSeated) &&
                player.GetComponent<AstronautPlayerVisual>().IsFirstPerson)
            {
                float phase = Time.time * 4f;
                float sway = hypoxia * hypoxia;
                view.transform.localPosition = new Vector3(Mathf.Sin(phase), Mathf.Sin(phase * 1.7f), 0) * (.055f * sway);
                view.transform.localRotation = Quaternion.Euler(
                    Mathf.Sin(phase * .8f) * 2f * sway, 0, Mathf.Sin(phase) * 5f * sway);
            }
        }

        void UpdateHatch(float deltaTime)
        {
            float previous = hatch;
            hatch = Mathf.MoveTowards(hatch, HatchOpen && InControl ? 1 : 0, deltaTime / 2.8f);
            if (hatchClip) hatchClip.SampleAnimation(visual.gameObject, Mathf.Lerp(104f / 25f, 0, hatch));
            if (hatchPurge && InControl && previous > 0 && hatch == 0 && !HatchOpen && IsInsideCabin())
                hatchPurge.Play();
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
                ship.position = Vector3.Lerp(new Vector3(-8, 10, 32), new Vector3(0, landing.y + .08f, 14), u);
                ship.rotation = Quaternion.Euler(Mathf.Lerp(14, 0, u), 180, Mathf.Lerp(6, 0, u));
            }
            else
            {
                float u = Mathf.Clamp01((t - 10) / 2);
                ship.position = Vector3.Lerp(new Vector3(0, landing.y + .08f, 14), landing, 1 - (1-u)*(1-u));
                float bounce = Mathf.Exp(-(t-10)*3) * Mathf.Sin((t-10)*17);
                ship.position += Vector3.up * Mathf.Abs(bounce) * .22f;
                // The broken strut leaves a visible list; preserve it when control begins.
                float settle = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(10, 11.3f, t));
                ship.rotation = Quaternion.Slerp(Quaternion.Euler(0,180,0), landedRotation, settle)
                    * Quaternion.Euler(bounce * 2.5f, 0, bounce * 3);
                if (t < 10.85f || !HasImpacted)
                    dust.transform.position = ship.position + Vector3.up * .70f;
                if (!HasImpacted)
                {
                    HasImpacted = true;
                    dust.Play();
                    impactAudio.Play();
                }
            }
            Vector3 cameraPosition, target;
            float shake = t < 10 ? .055f : Mathf.Exp(-(t-10)*2.4f)*.22f;
            if (t < 3.2f)
            { cameraPosition = cockpit.position; target = cockpitLook.position; view.fieldOfView = 68; }
            else if (t < 8.2f)
            { cameraPosition = ship.position + new Vector3(12, 5.5f, -15); target = ship.position + Vector3.up*2.5f; view.fieldOfView = 46; }
            else if (t < 12.5f)
            { cameraPosition = Vector3.Lerp(new Vector3(16, 4.8f, 2), new Vector3(12, 4.3f, -11), Mathf.SmoothStep(0,1,Mathf.InverseLerp(8.2f,12.5f,t))); target = ship.position + Vector3.up*2.4f; view.fieldOfView = 49; }
            else
            { cameraPosition = cockpit.position; target = cockpitLook.position; view.fieldOfView = 68; }
            float sinceImpact = t - 10f;
            float impactShake = sinceImpact >= 0 && sinceImpact < 1.7f
                ? Mathf.Exp(-sinceImpact * 3.3f) : 0f;
            bool exterior = t >= 3.2f && t < 12.5f;
            if (exterior)
            {
                cameraPosition = target + Quaternion.Euler(introPitch, introYaw, 0) * (cameraPosition - target);
                cameraPosition.y = Mathf.Max(.65f, cameraPosition.y);
            }
            view.transform.position = cameraPosition;
            if (exterior)
                view.transform.position += new Vector3(Mathf.Sin(t*49), Mathf.Sin(t*37), 0)*shake;
            view.transform.rotation = Quaternion.LookRotation(target - view.transform.position, exterior ? Vector3.up : ship.up);
            if (!exterior) view.transform.rotation *= Quaternion.Euler(introPitch, introYaw, 0);
            if (exterior && impactShake > 0)
            {
                var kick = new Vector3(Mathf.Sin(sinceImpact * 43f + .6f) * .47f,
                    Mathf.Cos(sinceImpact * 53f) * .54f, Mathf.Sin(sinceImpact * 36f) * .29f);
                view.transform.position += view.transform.rotation * (kick * impactShake);
                view.transform.rotation *= Quaternion.Euler(kick.y * 10f * impactShake, kick.x * 9f * impactShake, kick.x * 13f * impactShake);
            }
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
            hint.text = captured ? "МЫШЬ — ОБЗОР    ПРОБЕЛ — ПРОПУСТИТЬ    ESC — КУРСОР" : "ЩЕЛЧОК — ОБЗОР МЫШЬЮ    ПРОБЕЛ — ПРОПУСТИТЬ";
            if (crashStates) crashStates.EvaluateIntro(t);
            if (!InControl)
                player.transform.SetPositionAndRotation(spawn.position + Vector3.up * .03f,
                    Quaternion.Euler(0, ship.eulerAngles.y, 0));
        }
        void BeginControl()
        {
            var lookDirection = view.transform.forward;
            InControl = true; ship.position = landing; ship.rotation = landedRotation;
            player.transform.position = spawn.position + Vector3.up*.03f;
            var rig=player.GetComponent<FirstPersonPlayer>();
            view.transform.SetParent(rig.eye,false);
            view.transform.localPosition = Vector3.zero; view.transform.localRotation = Quaternion.identity;
            rig.Begin(lookDirection);
            if (oxygen)
            {
                oxygen.ResetReserve();

            }
            oxygenReturnMessageUntil = 0;
            player.enabled = true; bars.SetActive(false); fade.color = Color.clear; subtitle.text = "";
            chapter.text = status.text = hint.text = "";
            hud.gameObject.SetActive(true);
            hud.SelectSlot(2);
            Capture(true);
        }
        internal void RecaptureCursor()
        {
            Capture(true);
            var rig = player.GetComponent<FirstPersonPlayer>();
            if (rig.isActiveAndEnabled) rig.Capture(true);
        }
        void Capture(bool on) { captured = on; Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !on; }
        void PlayerUpdate()
        {
            var rig = player.GetComponent<FirstPersonPlayer>();
            oxygen.InsideCabin = IsInsideCabin();
            var keys = Application.isFocused ? Keys : null;
            bool seated = (rover && rover.Riding) || (shipPower && shipPower.PilotSeated);
            bool tabletWasOpen = tablet && tablet.IsOpen;
            TabletInUse = tablet && tablet.ReadInput(keys, keys != null && !seated);
            if(TabletInUse)rig.GetComponent<AstronautPlayerVisual>().ForceFirstPerson();
            if (tabletWasOpen && !tablet.IsOpen && keys != null && !seated) rig.Capture(true);
            bool powerControls = powerNetwork && powerNetwork.HandleInput(keys, Mouse.current,
                keys != null && !seated && !TabletInUse && !(placement && placement.Active));
            WiringInUse = powerNetwork && powerNetwork.Active;
            PlacementInUse = placement && placement.ReadInput(keys, Mouse.current, keys != null && !seated && !TabletInUse && !WiringInUse && !powerControls);
            bool mineControls = mine && mine.ProcessInput(keys, keys != null && !TabletInUse && !PlacementInUse && !WiringInUse && !powerControls && !seated);
            bool canFuelShip = shipPower && !shipPower.MethaneFueled && !seated && oxygen.InsideCabin &&
                shipPower.NearPilot(player.transform.position) && equipment && equipment.VisibleItem &&
                equipment.VisibleItem.supplyItem == SupplyItemId.MethaneTank && equipment.VisibleItem.charge >= .999f &&
                !TabletInUse && !PlacementInUse && !WiringInUse && !powerControls && !mineControls;
            if (canFuelShip && keys != null && keys.eKey.wasPressedThisFrame && shipPower.TryFuel(equipment.VisibleItem))
            {
                equipment.RefreshHeldVisual();
                if (economy) economy.Notify("КОРАБЛЬ ЗАПРАВЛЕН МЕТАНОМ");
                keys = null;
            }
            if (!mineControls && keys != null && !TabletInUse && !PlacementInUse && !WiringInUse && !powerControls && !seated && keys.eKey.wasPressedThisFrame && economy)
                if (economy.UsePortable(equipment.VisibleItem)) keys = null;
            if (TabletInUse) keys = null;
            if (keys != null && !TabletInUse && !PlacementInUse && !WiringInUse && !powerControls && !mineControls && keys.eKey.wasPressedThisFrame)
            {
                if (shipPower && shipPower.PilotSeated)
                {
                    if (Vector3.Dot(view.transform.forward, shipPower.pilotSeat.forward) > .7f)
                        shipPower.AttemptStart();
                    else shipPower.LeavePilot();
                    keys = null;
                }
                else if (shipPower && shipPower.NearPilot(player.transform.position) && oxygen.InsideCabin &&
                    (!airFilterMission || !airFilterMission.CanInstallAt(player.transform.TransformPoint(player.center), true))) shipPower.EnterPilot();
                else if (rover && rover.Riding) { if (rover.Grounded && !rover.Crashed) rover.Exit(player,rig,view); }
                else if (rover && rover.IsNear(player.transform.position)) rover.Board(player,rig);
                if (seated != ((rover && rover.Riding) || (shipPower && shipPower.PilotSeated))) keys = null;
            }
            bool riding = rover && rover.Riding;
            if (riding)
            {
                rover.UpdateView(keys);
                oxygen.StopThrust();
                float throttle = keys == null ? 0 : (keys.wKey.isPressed ? 1 : 0) - (keys.sKey.isPressed ? 1 : 0);
                float steering = keys == null ? 0 : (keys.dKey.isPressed ? 1 : 0) - (keys.aKey.isPressed ? 1 : 0);
                rover.Drive(throttle,steering,Time.deltaTime,player.transform);
                if (rover.Crashed)
                {
                    var crashVelocity=rover.CrashVelocity;
                    rover.Exit(player, rig, view);
                    rig.ApplyCrashInjury();
                    oxygen.StartSuitLeak();
                    PlayRoverExplosion(crashVelocity);
                    riding = false;
                }
            }
            else if (TabletInUse)
            {
                rig.CancelJumpCharge();
                rig.MovePlayer(Vector2.zero, false, Time.deltaTime);
            }
            else if (powerControls && keys != null && keys.escapeKey.wasPressedThisFrame)
                rig.MovePlayer(Vector2.zero, false, Time.deltaTime);
            else if (!shipPower || !shipPower.PilotSeated) rig.Tick();
            bool nearDoor = !riding && !(shipPower && shipPower.PilotSeated) &&
                !TabletInUse && !PlacementInUse && !WiringInUse &&
                Vector3.Distance(player.transform.position, exitPoint.position) < 7f;
            if (nearDoor && keys != null && keys.fKey.wasPressedThisFrame)
            { HatchOpen = !HatchOpen; keys = null; }
            oxygen.InsideCabin = IsInsideCabin();
            bool interact = keys != null && keys.eKey.wasPressedThisFrame && !mineControls && !powerControls && !WiringInUse && !PlacementInUse;
            bool wasCarryingPanel = shipPower && shipPower.Carrying;
            string powerHint = shipPower && !riding
                ? shipPower.Interact(player.transform.TransformPoint(player.center),oxygen.InsideCabin,interact,keys) : "";
            bool powerAction = (shipPower && wasCarryingPanel != shipPower.Carrying) ||
                (!string.IsNullOrEmpty(powerHint) && powerHint.StartsWith("E",System.StringComparison.Ordinal));
            string filterHint = airFilterMission && !riding && (!shipPower || !shipPower.PilotSeated)
                ? airFilterMission.UpdateInteraction(player.transform.TransformPoint(player.center),oxygen.InsideCabin,
                    interact && !powerAction)
                : "";
            bool refillEnabled = oxygen.SuitLeak || !airFilterMission || airFilterMission.Installed;
            oxygen.UpdateReserve(oxygen.InsideCabin && !HatchOpen && hatch < .02f,Time.deltaTime,refillEnabled);
            bool suffocating = oxygen.SuitLeak && !oxygen.Pressurized && oxygen.Amount <= .01f;
            hypoxia = Mathf.MoveTowards(hypoxia, suffocating ? 1f : 0f,
                Time.deltaTime * (suffocating ? 1f / RescueSeconds : .45f));
            UpdateSuitAlarm(rig.eye);
            if (suffocating && hypoxia >= 1f)
            {
                FailMission("Кислород закончился");
            }
            else if (!oxygen.SuitLeak && oxygen.Amount <= 0)
            {
                FailMission("Кислород закончился");
            }
            if (!string.IsNullOrEmpty(powerHint) && (string.IsNullOrEmpty(filterHint) || (shipPower && shipPower.PilotSeated))) filterHint = powerHint;
            string stationHint = economy && !riding && !TabletInUse && !PlacementInUse && string.IsNullOrEmpty(filterHint) && string.IsNullOrEmpty(powerHint)
                ? economy.Interact(interact) : "";
            if (!string.IsNullOrEmpty(stationHint)) filterHint = stationHint;
            if (equipment && !riding && !PlacementInUse && !WiringInUse && !powerControls && string.IsNullOrEmpty(powerHint) && string.IsNullOrEmpty(filterHint))
            {
                filterHint = equipment.Interact(player.transform.TransformPoint(player.center),interact);
                if (keys != null && !interact)
                {
                    string miningHint = equipment.MineAt(view, Mouse.current?.leftButton.isPressed == true);
                    if (!string.IsNullOrEmpty(miningHint) &&
                        (string.IsNullOrEmpty(filterHint) || equipment.VisibleItem && equipment.VisibleItem.canMineIron))
                        filterHint = miningHint;
                }
            }
            if (shipRepair)
            {
                shipRepair.Clear();
                if (!riding && !TabletInUse && !PlacementInUse && !WiringInUse && !powerControls && !oxygen.Thrusting)
                {
                    string repairHint = shipRepair.TickRepair(equipment, keys != null && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
                    if (!string.IsNullOrEmpty(repairHint)) filterHint = repairHint;
                }
            }
            if (mine && !string.IsNullOrEmpty(mine.Hint) && string.IsNullOrEmpty(filterHint)) filterHint = mine.Hint;
            if (canFuelShip && shipPower && !shipPower.MethaneFueled) filterHint = "E — ЗАПРАВИТЬ КОРАБЛЬ МЕТАНОМ";
            if (string.IsNullOrEmpty(filterHint) && equipment.VisibleItem)
            {
                var heldSupply = equipment.VisibleItem;
                if (heldSupply.supplyItem == SupplyItemId.Furnace || heldSupply.supplyItem == SupplyItemId.Platform || heldSupply.supplyItem == SupplyItemId.ChargingStation)
                    filterHint = "E — УСТАНОВИТЬ";
                else if (heldSupply.supplyItem == SupplyItemId.Medkit)
                    filterHint = rig.LegsInjured ? "E — ВЫЛЕЧИТЬ НОГИ" : "АПТЕЧКА · НОГИ ЗДОРОВЫ";
                else if (heldSupply.supplyItem == SupplyItemId.OxygenTank || heldSupply.supplyItem == SupplyItemId.MethaneTank || heldSupply.supplyItem == SupplyItemId.Battery)
                    filterHint = $"E — ИСПОЛЬЗОВАТЬ / ЗАПРАВИТЬ · {heldSupply.charge * 100:0}%";
            }
            if (PlacementInUse) filterHint = placement.Hint;
            if (powerControls && !string.IsNullOrEmpty(powerNetwork.Hint)) filterHint = powerNetwork.Hint;
            if (riding) filterHint = "WASD — УПРАВЛЕНИЕ    V — КАМЕРА    E — ВЫЙТИ";
            else if (string.IsNullOrEmpty(filterHint) && rover && rover.IsNear(player.transform.position))
                filterHint = "E — СЕСТЬ В ЛУНОХОД";
            if (hud.BodyStatus)
            {
                float legDamage = rig.LegsInjured ? Mathf.PingPong(Time.time * 3f, 1f) : 0f;
                hud.BodyStatus.SetDamage(AstronautStatusGraphic.BodyPart.LeftLeg, legDamage);
                hud.BodyStatus.SetDamage(AstronautStatusGraphic.BodyPart.RightLeg, legDamage);
                hud.BodyStatus.SetDamage(AstronautStatusGraphic.BodyPart.Torso, rig.BodyInjured ? .55f + Mathf.PingPong(Time.time * 2f, .45f) : 0);
            }
            UpdateMissionProgress();
            GetMissionObjective(out string missionTitle, out string missionStep, out Transform target, out string targetName);
            hud.Refresh(oxygen,airFilterMission,riding ? view.transform : rig.eye,keys,
                nearDoor && !TabletInUse,HatchOpen,refillEnabled,TabletInUse ? "" : filterHint,exitPoint,
                target,shipPower,equipment,missionTitle,missionStep,targetName);
            float haze = Mathf.SmoothStep(0f, .23f, Mathf.InverseLerp(0f, .34f, hypoxia));
            float clouding = Mathf.SmoothStep(0f, .36f, Mathf.InverseLerp(.27f, .72f, hypoxia));
            float blackout = Mathf.SmoothStep(0f, .37f, Mathf.InverseLerp(.65f, 1f, hypoxia));
            float pulse = Mathf.Sin(Time.time * Mathf.Lerp(4f, 9f, hypoxia)) * clouding * .14f;
            float fog = Mathf.Min(.88f, haze + clouding + blackout + pulse * (1f - hypoxia));
            fade.color = Color.Lerp(new Color(.68f, .74f, .77f, fog),
                new Color(.21f, .25f, .29f, fog), blackout / .37f);
            subtitle.text = suitOxygenDepleted ? "" :
                oxygen.SuitLeak && !oxygen.Pressurized ? "РАЗГЕРМЕТИЗАЦИЯ СКАФАНДРА    •    ВЕРНИСЬ В КАБИНУ" :
                Time.time < oxygenReturnMessageUntil ? "КИСЛОРОД ЗАКОНЧИЛСЯ    •    ВОЗВРАТ В КАБИНУ" : "";
            if (player.transform.position.y < -20 && (!mine || !mine.ContainsSafeDepth(player.transform.position))) rig.Teleport(spawn.position+Vector3.up*.1f);
        }

        void UpdateMissionProgress()
        {
            if (airFilterMission && airFilterMission.Installed) airRestored = true;
            if (rover && rover.Riding && !rover.Crashed && ship &&
                Vector3.Distance(rover.transform.position, ship.position) <= 25f) roverAtBase = true;
            if (shipPower && (shipPower.Carrying || shipPower.PanelInstalled)) panelRecovered = true;
            if (shipPower && shipPower.PanelInstalled) panelInstalledOnce = true;
            if (mine && mine.NearLake(player.transform.position)) reachedLake = true;
            if (shipPower && shipPower.MethaneFueled) methaneDelivered = true;
            for (int i = 0; i < 3 && equipment; i++)
            {
                var item = equipment.SlotItem(i);
                if (item && item.supplyItem == SupplyItemId.MethaneTank && item.charge >= .999f &&
                    ship && Vector3.Distance(player.transform.position, ship.position) <= 25f) methaneDelivered = true;
            }
            if (Time.time >= nextPlatformCheck)
            {
                nextPlatformCheck = Time.time + 1f;
                hasPlatform = hasFurnace = hasChargingStation = false;
                foreach (var structure in FindObjectsByType<PlacedSupply>(FindObjectsSortMode.None))
                {
                    if (structure.kind == SupplyItemId.Platform) hasPlatform = true;
                    else if (structure.kind == SupplyItemId.Furnace) hasFurnace = true;
                    else if (structure.kind == SupplyItemId.ChargingStation) hasChargingStation = true;
                }
                hasDrill = hasOxygenTank = hasMethaneTank = hasHammer = false;
                oxygenTankFull = false;
                drillFound = null;
                foreach (var item in FindObjectsByType<CarryableItem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (item.supplyItem == SupplyItemId.Drill) { hasDrill = true; if (!drillFound || item.charge > drillFound.charge) drillFound = item; }
                    else if (item.supplyItem == SupplyItemId.OxygenTank) { hasOxygenTank = true; if (item.charge >= .99f) oxygenTankFull = true; }
                    else if (item.supplyItem == SupplyItemId.MethaneTank) hasMethaneTank = true;
                    else if (item.supplyItem == SupplyItemId.Hammer) hasHammer = true;
                }
            }
            if (drillFound && drillFound.charge > 0) { drillPrepared = true; batteryCharged = true; }
            if (drillPrepared && oxygenTankFull && hasMethaneTank) expeditionReady = true;
        }

        internal void RecordChargedBattery() => batteryCharged = true;
        internal void RecordPreparedDrill() { drillPrepared = true; batteryCharged = true; }

        void GetMissionObjective(out string title, out string step, out Transform target, out string targetName)
        {
            target = null;
            targetName = "";
            if (!airRestored)
            {
                CurrentMissionNumber = 1;
                title = "ВОССТАНОВИТЬ ВОЗДУХ";
                step = airFilterMission && airFilterMission.Installed
                    ? (HatchOpen ? "Закрой люк и пополни кислород" : "Пополняй кислород в кабине")
                    : airFilterMission ? airFilterMission.HudStep(HatchOpen) : "Установи воздушный фильтр";
                if (airFilterMission && airFilterMission.Carrying) { target = exitPoint; targetName = "КАПСУЛА"; }
                else if (airFilterMission && !airFilterMission.Installed && airFilterMission.recoveryFilter)
                    { target = airFilterMission.recoveryFilter.transform; targetName = "ФИЛЬТР"; }
            }
            else if (!roverAtBase && rover)
            {
                CurrentMissionNumber = 2;
                title = "ВЕРНУТЬ ЛУНОХОД";
                step = rover.Riding ? "Привези луноход к кораблю" : "Найди луноход и сядь за руль";
                target = rover.Riding ? exitPoint : rover.transform;
                targetName = rover.Riding ? "КАПСУЛА" : "ЛУНОХОД";
            }
            else if (!panelRecovered && shipPower)
            {
                CurrentMissionNumber = 3;
                title = "НАЙТИ СОЛНЕЧНУЮ ПАНЕЛЬ";
                step = "Доберись до панели и забери её";
                target = shipPower.NavigationTarget;
                targetName = "ПАНЕЛЬ";
            }
            else if (shipPower && !panelInstalledOnce)
            {
                CurrentMissionNumber = 4;
                title = "УСТАНОВИТЬ СОЛНЕЧНУЮ ПАНЕЛЬ";
                step = !shipPower.Carrying ? "Подними солнечную панель" : hasPlatform
                    ? "Установи панель на свободную площадку"
                    : "Добудь руду и закажи площадку в планшете";
                if (!shipPower.Carrying) { target = shipPower.NavigationTarget; targetName = "ПАНЕЛЬ"; }
            }
            else if (economy && economy.TotalIngotsCollected == 0)
            {
                CurrentMissionNumber = 5;
                title = "ПЕРЕПЛАВИТЬ РУДУ";
                step = !hasFurnace ? "Закажи печь и установи её на площадку" :
                    "Подключи печь к панели и переплавь руду";
            }
            else if (!batteryCharged)
            {
                CurrentMissionNumber = 6;
                title = "ЗАРЯДИТЬ АККУМУЛЯТОР";
                step = !hasChargingStation ? "Закажи и установи зарядную станцию на площадку" :
                    "Подключи станцию к панели и заряди аккумулятор";
            }
            else if (!expeditionReady)
            {
                CurrentMissionNumber = 7;
                title = "ПОДГОТОВИТЬСЯ К ПЕЩЕРЕ";
                step = !hasDrill ? "Закажи дрель" : !drillPrepared ? "Вставь заряженный аккумулятор в дрель" :
                    !hasOxygenTank ? "Закажи кислородный баллон" : !oxygenTankFull ?
                    "Наполни кислородный баллон в герметичной кабине" : "Закажи баллон для метана";
            }
            else if (!reachedLake && mine)
            {
                CurrentMissionNumber = 8;
                title = "ДОБРАТЬСЯ ДО ОЗЕРА";
                step = "Расчисти завал дрелью и перелети через пропасть";
                target = mine.transform; targetName = "ПЕЩЕРА";
            }
            else if (!methaneDelivered && mine)
            {
                CurrentMissionNumber = 9;
                title = "ДОБЫТЬ МЕТАН";
                bool holdingFull = false;
                for (int i = 0; i < 3 && equipment; i++)
                {
                    var item = equipment.SlotItem(i);
                    if (item && item.supplyItem == SupplyItemId.MethaneTank && item.charge >= .999f) holdingFull = true;
                }
                step = holdingFull ? "Верни полный баллон к кораблю" : !hasMethaneTank ?
                    "Закажи баллон для метана" : "Наполни баллон у озера и вернись к кораблю";
                target = holdingFull ? exitPoint : mine.transform; targetName = holdingFull ? "КАПСУЛА" : "ОЗЕРО";
            }
            else if (crashStates && !crashStates.AllRepaired)
            {
                CurrentMissionNumber = 10;
                title = "ПОЧИНИТЬ КОРАБЛЬ";
                step = !hasHammer ? "Закажи молоток за слиток" :
                    "Почини повреждения молотком · " + crashStates.RepairCount + "/5";
                target = exitPoint; targetName = "КОРАБЛЬ";
            }
            else if (shipPower && !shipPower.MethaneFueled)
            {
                CurrentMissionNumber = 11;
                title = "ЗАПРАВИТЬ КОРАБЛЬ";
                bool holdingFull = false;
                for (int i = 0; i < 3 && equipment; i++)
                {
                    var item = equipment.SlotItem(i);
                    if (item && item.supplyItem == SupplyItemId.MethaneTank && item.charge >= .999f) holdingFull = true;
                }
                step = holdingFull ? "С баллоном метана подойди к креслу пилота" :
                    "Возьми полный баллон метана или наполни его у озера";
                target = holdingFull || !mine ? exitPoint : mine.transform;
                targetName = holdingFull || !mine ? "КОРАБЛЬ" : "ОЗЕРО";
            }
            else if (shipPower && !shipPower.FinalSystemsChecked)
            {
                CurrentMissionNumber = 12;
                title = "ПРОВЕРИТЬ КОРАБЛЬ";
                step = HatchOpen ? "Закрой люк и проверь двигатель" : "Сядь в кресло пилота и проверь двигатель";
                target = exitPoint; targetName = "КОРАБЛЬ";
            }
            else
            {
                CurrentMissionNumber = 13;
                title = "ВЕРНУТЬСЯ ДОМОЙ";
                step = "Из кресла пилота нажми E — запуск";
                target = exitPoint; targetName = "КОРАБЛЬ";
            }
        }
        public void EndCaveFall()
        {
            FailMission("Падение в пропасть");
            fade.color = new Color(.12f, .14f, .17f, .88f);
        }

        void FailMission(string reason)
        {
            if (suitOxygenDepleted) return;
            suitOxygenDepleted = true;
            FailureReason = reason;
            ResetTablet();
            player.GetComponent<FirstPersonPlayer>().CancelJumpCharge();
            if (oxygen) oxygen.StopThrust();
            subtitle.text = "";
        }

        void UpdateSuitAlarm(Transform eye)
        {
            if (!oxygen.SuitLeak)
            {
                if (suitAlarmLight) suitAlarmLight.enabled = false;
                return;
            }

            if (!suitAlarmLight)
            {
                var emitter = new GameObject("Suit emergency light");
                emitter.transform.SetParent(eye, false);
                emitter.transform.localPosition = new Vector3(.2f, -.32f, .3f);
                suitAlarmLight = emitter.AddComponent<Light>();
                suitAlarmLight.type = LightType.Point;
                suitAlarmLight.color = new Color(1f, .06f, .025f);
                suitAlarmLight.range = 2.6f;
            }

            suitAlarmLight.enabled = true;
            suitAlarmLight.intensity = Mathf.Lerp(.35f, 2f, Mathf.PingPong(Time.time * 3f, 1f));
        }

        void PlayRoverExplosion(Vector3 inheritedVelocity)
        {
            var breakup=rover.GetComponent<RoverBreakup>();
            if(breakup)breakup.Explode(player,inheritedVelocity);
            var effect = new GameObject("Rover explosion");
            roverBurst=effect;
            effect.transform.position = rover.transform.position;
            var burst = effect.AddComponent<ParticleSystem>();
            burst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = burst.main;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.35f, .95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 8f);
            main.startSize = new ParticleSystem.MinMaxCurve(.3f, 1.1f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, .2f, .02f), new Color(1f, .8f, .25f));
            main.stopAction = ParticleSystemStopAction.Destroy;
            var emission = burst.emission;
            emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)64) });
            var shape = burst.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .5f;
            burst.GetComponent<ParticleSystemRenderer>().sharedMaterial =
                dust.GetComponent<ParticleSystemRenderer>().sharedMaterial;
            burst.Play();
            GameAudio.Play(AudioCue.Explosion, effect.transform.position);
        }

        bool IsInsideCabin()
        {
            var breathingPoint = player.transform.TransformPoint(player.center);
            return oxygenCabin.Contains(visual.InverseTransformPoint(breathingPoint));
        }
        internal bool InStormShelter => IsInsideCabin() && !HatchOpen;
        void OnDisable() { Cursor.lockState=CursorLockMode.None;Cursor.visible=true; }
    }
}
