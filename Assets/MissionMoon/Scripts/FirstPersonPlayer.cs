using UnityEngine;
using UnityEngine.InputSystem;

namespace MissionMoon
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonPlayer : MonoBehaviour
    {
        public Transform eye;
        public float moveSpeed = 2.2f;
        public float gravity = 1.62f;
        [Min(0)] public float jumpHeight = .45f;
        [Min(0)] public float chargedJumpHeight = 3.6f;
        [Min(.05f)] public float jumpChargeTime = 1.15f;
        public float sensitivity = .095f;
        const float LegInjuryDrop = 18f;
        const float InjuredWalkMultiplier = .3f;
        float yaw, pitch, fallSpeed;
        float airbornePeak = float.NegativeInfinity;
        Vector3 stormVelocity;
        bool stormLandingInjury;
        public bool LegsInjured { get; private set; }
        public bool BodyInjured { get; private set; }
        public void HealLegs() => LegsInjured = false;
        public void ResetLegInjury() { LegsInjured = false; BodyInjured = false; }
        public void ApplyCrashInjury()
        {
            BodyInjured=true;
            GetComponent<AstronautPlayerVisual>().ForceFirstPerson();
        }
        Vector3 groundVelocity;
        Vector3 airVelocity;
        OxygenReserve oxygen;
        bool captured;
        bool chargingJump;
        float jumpChargeSeconds;
        [SerializeField] RectTransform jumpMeter, jumpFill;
        AstronautPlayerVisual astronaut;
        CharacterController Controller => GetComponent<CharacterController>();

        internal bool ApplyStormGust(Vector3 impulse)
        {
            if (!Controller.enabled || !gameObject.activeInHierarchy) return false;
            stormVelocity = Vector3.ClampMagnitude(new Vector3(impulse.x, 0, impulse.z), 12);
            fallSpeed = Mathf.Max(fallSpeed, impulse.y);
            stormLandingInjury = true;
            CancelJumpCharge();
            return true;
        }

        void InjureLegs()
        {
            bool newlyInjured = !LegsInjured;
            LegsInjured = true;
            if (newlyInjured) GameAudio.Play(AudioCue.Bones);
            if (astronaut) astronaut.ForceFirstPerson();
            if (newlyInjured && stormLandingInjury)
            {
                var economy = FindAnyObjectByType<LunarEconomy>();
                if (economy) economy.Notify("ТРАВМА НОГ · НУЖНА АПТЕЧКА");
            }
        }

        public void Teleport(Vector3 position)
        {
            var c=Controller;bool wasEnabled=c.enabled;c.enabled=false;
            transform.position=position;fallSpeed=0;c.enabled=wasEnabled;
            groundVelocity = Vector3.zero;
            airVelocity = Vector3.zero;
            stormVelocity = Vector3.zero; stormLandingInjury = false;
            airbornePeak = float.NegativeInfinity;
            CancelJumpCharge();
        }

        public void Begin(Vector3 direction)
        {
            yaw = Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;
            pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(direction.y,-1,1))*Mathf.Rad2Deg,-80,80);
            fallSpeed=0; ApplyLook(); Capture(Application.isFocused);
            groundVelocity = Vector3.zero;
            airVelocity = Vector3.zero;
            stormVelocity = Vector3.zero; stormLandingInjury = false;
            airbornePeak = float.NegativeInfinity;
            oxygen = GetComponent<OxygenReserve>();
            astronaut = GetComponent<AstronautPlayerVisual>();
            if (astronaut) astronaut.Begin(Controller);
        }
        public void EndVisual()
        {
            CancelJumpCharge();
            var visual = GetComponent<AstronautPlayerVisual>();
            if (visual) visual.End();
        }
        internal void Capture(bool value)
        {
            captured=value;Cursor.lockState=value?CursorLockMode.Locked:CursorLockMode.None;Cursor.visible=!value;
            if (!value) CancelJumpCharge();
        }

        public void CreateJumpMeter(Canvas canvas)
        {
            if (!canvas || jumpMeter) return;
            jumpMeter = MakeMeterImage("Jump Charge", canvas.transform, new Color(.035f,.055f,.07f,.92f));
            jumpMeter.anchorMin = jumpMeter.anchorMax = new Vector2(.5f,0);
            jumpMeter.anchoredPosition = new Vector2(0,158);
            jumpMeter.sizeDelta = new Vector2(250,12);
            jumpFill = MakeMeterImage("Charge Fill", jumpMeter, new Color(1,.63f,.20f,1));
            jumpFill.anchorMin = Vector2.zero;
            jumpFill.offsetMin = new Vector2(2,2);
            jumpFill.offsetMax = new Vector2(-2,-2);
            CancelJumpCharge();
        }

        internal static RectTransform MakeMeterImage(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent,false);
            var image = go.GetComponent<UnityEngine.UI.Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        internal void CancelJumpCharge()
        {
            chargingJump = false;
            jumpChargeSeconds = 0;
            if (jumpMeter) jumpMeter.gameObject.SetActive(false);
        }

        void UpdateJumpCharge(bool pressed, bool held, bool released, float deltaTime, out bool jump, out float charge)
        {
            jump = false;
            charge = 0;
            if (!captured || !HasGroundSupport(Controller)) { CancelJumpCharge(); return; }
            if (pressed)
            {
                chargingJump = true;
                jumpChargeSeconds = 0;
            }
            if (!chargingJump) return;
            if (held) jumpChargeSeconds += deltaTime;
            charge = Mathf.Clamp01(jumpChargeSeconds / Mathf.Max(.05f,jumpChargeTime));
            if (released)
            {
                jump = true;
                CancelJumpCharge();
                return;
            }
            if (!held) { CancelJumpCharge(); return; }
            if (jumpMeter)
            {
                jumpMeter.gameObject.SetActive(true);
                jumpFill.gameObject.SetActive(charge > 0);
                jumpFill.anchorMax = new Vector2(charge,1);
            }
        }
        void ApplyLook() { transform.rotation=Quaternion.Euler(0,yaw,0);eye.localRotation=Quaternion.Euler(pitch,0,0); }
        public void Tick()
        {
            if(!Application.isFocused)
            {
                if (captured) Capture(false);
                MovePlayer(Vector2.zero,false,Time.deltaTime);
                return;
            }
            var keys=Keyboard.current;var mouse=Mouse.current;
            if(keys!=null&&keys.escapeKey.wasPressedThisFrame)Capture(false);
            if(!captured&&mouse!=null&&mouse.leftButton.wasPressedThisFrame)Capture(true);
            if(captured&&mouse!=null)
            {
                var delta=mouse.delta.ReadValue();yaw+=delta.x*sensitivity;pitch=Mathf.Clamp(pitch-delta.y*sensitivity,-80,80);ApplyLook();
            }
            Vector2 input=Vector2.zero;
            if(captured&&keys!=null)input=new Vector2((keys.dKey.isPressed?1:0)-(keys.aKey.isPressed?1:0),(keys.wKey.isPressed?1:0)-(keys.sKey.isPressed?1:0));
            var space = keys?.spaceKey;
            UpdateJumpCharge(space != null && space.wasPressedThisFrame, space != null && space.isPressed,
                space != null && space.wasReleasedThisFrame, Time.deltaTime, out bool jump, out float charge);
            bool thrust = captured && keys != null && (keys.leftShiftKey.isPressed || keys.rightShiftKey.isPressed);
            MovePlayer(input,jump,Time.deltaTime,charge,thrust);
        }
        public void MovePlayer(Vector2 input,bool jump,float deltaTime,float charge = 0,bool thrust = false)
        {
            input=Vector2.ClampMagnitude(input,1);
            var controller=Controller;
            bool wasGrounded = HasGroundSupport(controller);
            bool canThrust = thrust && oxygen && !oxygen.InsideCabin && !oxygen.Pressurized && oxygen.Amount > 0;
            float height = Mathf.Lerp(jumpHeight, Mathf.Max(jumpHeight,chargedJumpHeight), Mathf.Clamp01(charge));
            bool jumped = jump && wasGrounded && height > 0;
            float jumpFlightTime = 0;
            if (wasGrounded && fallSpeed < 0) fallSpeed = canThrust ? 0 : -1;
            if(jumped)
            {
                float acceleration = Mathf.Max(.01f,gravity);
                fallSpeed = Mathf.Sqrt(2*acceleration*height);
                jumpFlightTime = 2*fallSpeed/acceleration;
            }
            fallSpeed-=gravity*deltaTime;
            float speed = LegsInjured ? moveSpeed * InjuredWalkMultiplier : moveSpeed;
            var targetVelocity = (transform.right*input.x+transform.forward*input.y)*speed;
            if (wasGrounded)
            {
                float acceleration = input.sqrMagnitude > 0 ? 14f : 28f;
                groundVelocity = canThrust
                    ? Vector3.Lerp(groundVelocity,targetVelocity,1-Mathf.Exp(-2.5f*deltaTime))
                    : Vector3.MoveTowards(groundVelocity,targetVelocity,acceleration*deltaTime);
                airVelocity = groundVelocity;
            }
            if (oxygen)
            {
                oxygen.StopThrust();
                if (canThrust)
                {
                    // The palms eject gas toward the crosshair; recoil accelerates the player away from it.
                    var velocity = oxygen.ApplyThrust(airVelocity+Vector3.up*fallSpeed,-eye.forward,deltaTime);
                    fallSpeed = velocity.y;
                    airVelocity = new Vector3(velocity.x,0,velocity.z);
                    if (wasGrounded) groundVelocity = airVelocity;
                }
            }
            var horizontal = wasGrounded ? groundVelocity : oxygen && !oxygen.InsideCabin ? airVelocity : targetVelocity;
            var before = transform.position;
            var collisions=controller.Move((horizontal+stormVelocity+Vector3.up*fallSpeed)*deltaTime);
            stormVelocity = Vector3.MoveTowards(stormVelocity,Vector3.zero,(wasGrounded ? 10f : 1.4f)*deltaTime);
            if ((collisions&CollisionFlags.Sides)!=0) stormVelocity *= .25f;
            if((collisions&CollisionFlags.Above)!=0&&fallSpeed>0)fallSpeed=0;
            if ((!wasGrounded || canThrust) && (collisions&CollisionFlags.Sides)!=0 && deltaTime > 0)
            {
                var actual = transform.position-before;
                actual.y = 0;
                airVelocity = Vector3.ClampMagnitude(actual/deltaTime,airVelocity.magnitude);
                if (wasGrounded) groundVelocity = airVelocity;
            }
            bool grounded = HasGroundSupport(controller);
            if (stormLandingInjury && (grounded || (collisions&CollisionFlags.Sides)!=0))
            {
                InjureLegs();
                stormLandingInjury = false;
            }
            if (!wasGrounded || !grounded)
                airbornePeak = Mathf.Max(airbornePeak, Mathf.Max(before.y, transform.position.y));
            if (grounded)
            {
                if (!wasGrounded)
                {
                    if (fallSpeed < -1.5f) GameAudio.Play(AudioCue.Landing, null, Mathf.Clamp01(-fallSpeed / 6));
                    groundVelocity = Vector3.zero;
                    if (airbornePeak - transform.position.y >= LegInjuryDrop)
                    {
                        InjureLegs();
                    }
                }
                airbornePeak = float.NegativeInfinity;
            }
            if (astronaut)
            {
                var movement = transform.position - before;
                movement.y = 0;
                var localMovement = transform.InverseTransformDirection(movement);
                astronaut.Animate(jumpFlightTime, wasGrounded, grounded, new Vector2(localMovement.x,localMovement.z),
                    deltaTime, oxygen && oxygen.Thrusting);
            }
        }

        bool HasGroundSupport(CharacterController controller)
        {
            if (fallSpeed > 0) return false;
            if (controller.isGrounded) return true;

            // A short probe keeps the landing pose stable across the seams of the crater mesh.
            var feet = transform.TransformPoint(controller.center - Vector3.up * (controller.height * .5f));
            if (!Physics.Raycast(feet + Vector3.up*.12f,Vector3.down,out var hit,.18f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) return false;
            return hit.collider != controller && hit.normal.y >= Mathf.Cos(controller.slopeLimit*Mathf.Deg2Rad);
        }
        void OnDisable(){Capture(false);}
    }
}
