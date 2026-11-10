using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace MissionMoon
{
    public sealed class AstronautPlayerVisual : MonoBehaviour
    {
        public Animator animator;
        public Transform eye;
        public Camera view;
        public SkinnedMeshRenderer body;
        public float landingDuration;
        string state;
        float landingRemaining;
        float jumpClipDuration;
        float jumpTimeRemaining;
        float gaitReferenceSpeed;
        float cameraStep, cameraWalkBlend, cameraKick;
        Vector3 cameraMotion;
        static readonly int JumpRate = Animator.StringToHash("JumpRate");
        static readonly int GaitRate = Animator.StringToHash("GaitRate");
        static readonly int MoveX = Animator.StringToHash("MoveX");
        static readonly int MoveY = Animator.StringToHash("MoveY");
        bool thirdPerson, sitting;
        int forcedFirstPersonFrame = -1;
        Transform seatHips;
        readonly System.Collections.Generic.Dictionary<Transform,Quaternion> standingPose = new();
        public bool IsFirstPerson => !thirdPerson;
        public bool IsSeated => sitting;

        public void Begin(CharacterController controller)
        {
            if (sitting) StandFromRover();
            animator.enabled = true;
            animator.transform.localScale = Vector3.one * (controller.height / 1.95f);
            animator.transform.localPosition = Vector3.up * (controller.center.y - controller.height * .5f);
            animator.gameObject.SetActive(true);
            thirdPerson = false;
            body.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            landingRemaining = 0;
            state = null;
            cameraStep = cameraWalkBlend = cameraKick = 0;
            cameraMotion = Vector3.zero;
            foreach (var clip in animator.runtimeAnimatorController.animationClips)
            {
                if (clip.name.EndsWith("|Jump", System.StringComparison.Ordinal)) jumpClipDuration = clip.length;
                if (clip.name.EndsWith("|Walk", System.StringComparison.Ordinal))
                    gaitReferenceSpeed = .58f * animator.transform.localScale.x / (.5f * clip.length);
            }
            Play("Idle");
        }

        public void SitInRover(Transform seat)
        {
            sitting = true;
            thirdPerson = true;
            body.shadowCastingMode = ShadowCastingMode.On;
            animator.enabled = false;
            var bones = animator.GetComponentsInChildren<Transform>(true);
            Transform Bone(string name) => System.Array.Find(bones,t => t.name == name);
            seatHips = Bone("Hips");
            AlignRoverSeat(seat);

            void Aim(string from,string to,Vector3 direction)
            {
                var joint = Bone(from);
                var next = Bone(to);
                if (!joint || !next) return;
                standingPose[joint] = joint.localRotation;
                joint.rotation = Quaternion.FromToRotation(next.position-joint.position,
                    transform.TransformDirection(direction)) * joint.rotation;
            }

            foreach (string side in new[]{".L",".R"})
            {
                float sign = side == ".L" ? -1 : 1;
                var foot = Bone("Foot"+side);
                var footRotation = foot ? foot.rotation : Quaternion.identity;
                if (foot) standingPose[foot] = foot.localRotation;
                Aim("UpperLeg"+side,"LowerLeg"+side,new Vector3(sign*.12f,-.22f,1f));
                Aim("LowerLeg"+side,"Foot"+side,new Vector3(0,-1f,.16f));
                if (foot) foot.rotation = footRotation;
                Aim("UpperArm"+side,"Forearm"+side,new Vector3(sign*.16f,-.68f,.72f));
                Aim("Forearm"+side,"Hand"+side,new Vector3(0,.13f,1f));
            }
            AlignRoverSeat(seat);
        }

        public void AlignRoverSeat(Transform seat)
        {
            transform.SetPositionAndRotation(seat.position,seat.rotation);
            if (seatHips) transform.position += seat.position - seatHips.position;
        }

        public void StandFromRover()
        {
            foreach (var pose in standingPose) pose.Key.localRotation = pose.Value;
            standingPose.Clear();
            sitting = false;
            seatHips = null;
            animator.enabled = true;
        }

        public void End()
        {
            animator.gameObject.SetActive(false);
            if (view.transform.parent == eye) view.transform.localPosition = Vector3.zero;
        }

        public void ForceFirstPerson()
        {
            thirdPerson=false;forcedFirstPersonFrame=Time.frameCount;
            if(!sitting&&body)body.shadowCastingMode=ShadowCastingMode.ShadowsOnly;
            if(!sitting&&view&&view.transform.parent==eye)view.transform.localPosition=cameraMotion;
        }

        public void Animate(float jumpFlightTime, bool wasGrounded, bool grounded, Vector2 movement, float deltaTime, bool thrusting)
        {
            if (!animator.gameObject.activeSelf) return;
            float speed = deltaTime > 0 ? movement.magnitude / deltaTime : 0;
            cameraStep += movement.magnitude * 6f;
            cameraWalkBlend = Mathf.MoveTowards(cameraWalkBlend,
                grounded && jumpFlightTime <= 0 ? Mathf.Clamp01(speed / 2.2f) : 0, deltaTime * 7f);
            if (jumpFlightTime > 0) cameraKick = .028f;
            else if (!wasGrounded && grounded) cameraKick = -.048f;
            else cameraKick = Mathf.MoveTowards(cameraKick,0,deltaTime * .19f);
            cameraMotion = new Vector3(Mathf.Sin(cameraStep) * .012f * cameraWalkBlend,
                Mathf.Cos(cameraStep * 2f) * .014f * cameraWalkBlend + cameraKick,0);
            if (jumpFlightTime > 0)
            {
                landingRemaining = 0;
                jumpTimeRemaining = jumpFlightTime;
                animator.SetFloat(JumpRate, jumpClipDuration / jumpFlightTime);
                Play("Jump");
                return;
            }
            if (!grounded)
            {
                jumpTimeRemaining -= deltaTime;
                if (thrusting || state != "Jump" || jumpTimeRemaining <= 0) Play("Float");
                return;
            }
            if (!wasGrounded)
            {
                landingRemaining = landingDuration;
                Play("Land");
                return;
            }
            landingRemaining -= deltaTime;
            if (speed > .08f && landingRemaining <= landingDuration - .065f)
            {
                Vector2 direction = movement.normalized;
                float sideWeight = Mathf.Abs(direction.x)/(Mathf.Abs(direction.x)+Mathf.Abs(direction.y));
                float stride = Mathf.Lerp(direction.y < 0 ? .46f : .58f,.32f,sideWeight);
                float rate = speed / Mathf.Max(.1f,gaitReferenceSpeed * stride/.58f);
                float damping = state == "Walk" ? .06f : 0;
                animator.SetFloat(GaitRate,rate,damping,deltaTime);
                animator.SetFloat(MoveX,direction.x,damping,deltaTime);
                animator.SetFloat(MoveY,direction.y,damping,deltaTime);
                Play("Walk");
            }
            else if (landingRemaining <= 0) Play("Idle");
        }

        void Play(string next)
        {
            if (state == next) return;
            state = next;
            animator.CrossFadeInFixedTime(next, next == "Land" ? .07f : .12f);
        }

        void LateUpdate()
        {
            if (PauseMenu.BlocksGameplayInput) return;
            if (sitting || !animator.gameObject.activeSelf || view.transform.parent != eye) return;
            if (Time.frameCount != forcedFirstPersonFrame && Application.isFocused && Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame)
                thirdPerson = !thirdPerson;
            body.shadowCastingMode = thirdPerson ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
            if (!thirdPerson) { view.transform.localPosition = cameraMotion; return; }

            // Helmet distress rotation belongs to first person, not the follow camera.
            view.transform.localRotation = Quaternion.identity;
            const float cameraDistance = 3f;
            float distance = cameraDistance;
            foreach (var hit in Physics.SphereCastAll(eye.position, .12f, -eye.forward, cameraDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(transform)) distance = Mathf.Min(distance, Mathf.Max(0, hit.distance - .08f));
            view.transform.localPosition = Vector3.back * distance + cameraMotion * (.72f * Mathf.Clamp01(distance / .65f));
            if (distance < .65f) body.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        }
    }
}
