using UnityEngine;
using UnityEngine.Rendering;

namespace MissionMoon
{
    [RequireComponent(typeof(OxygenReserve))]
    [DefaultExecutionOrder(20)]
    public sealed class PalmThrustEffects : MonoBehaviour
    {
        [SerializeField] Material particleMaterial;
        [SerializeField] Mesh leftViewMesh, rightViewMesh;
        OxygenReserve oxygen;
        AstronautPlayerVisual visual;
        AirFilterMission filterMission;
        Transform leftHand, rightHand, leftForearm, rightForearm, leftUpperArm, rightUpperArm;
        Transform leftNozzle, rightNozzle;
        Transform leftView, rightView;
        Vector3 leftViewNozzle, rightViewNozzle;
        ParticleSystem leftJet, rightJet;
        float pose;
        RightHandInventory inventory;
        public float PresentationPose => pose;

        CharacterController playerCollider;

        void Start()
        {
            oxygen = GetComponent<OxygenReserve>();
            inventory = GetComponent<RightHandInventory>();
            playerCollider = GetComponent<CharacterController>();
            visual = GetComponent<AstronautPlayerVisual>();
            filterMission = FindAnyObjectByType<AirFilterMission>();
            if (!visual || !visual.body || !particleMaterial) return;
            foreach (var bone in visual.body.bones)
            {
                if (bone.name == "Hand.L") leftHand = bone;
                if (bone.name == "Hand.R") rightHand = bone;
                if (bone.name == "Forearm.L") leftForearm = bone;
                if (bone.name == "Forearm.R") rightForearm = bone;
                if (bone.name == "UpperArm.L") leftUpperArm = bone;
                if (bone.name == "UpperArm.R") rightUpperArm = bone;
                if (bone.name == "PalmNozzle.L") leftNozzle = bone;
                if (bone.name == "PalmNozzle.R") rightNozzle = bone;
            }
            if (leftHand && leftForearm) leftJet = CreateJet("Left Palm Jet");
            if (rightHand && rightForearm) rightJet = CreateJet("Right Palm Jet");
            leftView = CreateViewArm(leftViewMesh,"Left View Arm",out leftViewNozzle);
            rightView = CreateViewArm(rightViewMesh,"Right View Arm",out rightViewNozzle);
        }

        Transform CreateViewArm(Mesh mesh, string name, out Vector3 nozzlePosition)
        {
            nozzlePosition = new Vector3(0,0,.055f);
            if (!mesh) return null;
            var arm = new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            arm.transform.SetParent(visual.view.transform,false);
            arm.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = arm.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = visual.body.sharedMaterials;
            int nozzleSlot = System.Array.FindIndex(renderer.sharedMaterials,m => m && m.name == "Palm_Nozzle_Core");
            if (nozzleSlot >= 0)
            {
                var triangles = mesh.GetTriangles(nozzleSlot);
                var vertices = mesh.vertices;
                if (triangles.Length > 0)
                {
                    var bounds = new Bounds(vertices[triangles[0]],Vector3.zero);
                    foreach (int index in triangles) bounds.Encapsulate(vertices[index]);
                    nozzlePosition = bounds.center;
                }
            }
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            arm.SetActive(false);
            return arm.transform;
        }

        ParticleSystem CreateJet(string name)
        {
            var emitter = new GameObject(name);
            emitter.transform.SetParent(transform,false);
            var jet = emitter.AddComponent<ParticleSystem>();
            jet.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = jet.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.18f,.30f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4.5f,7f);
            main.startSize = new ParticleSystem.MinMaxCurve(.028f,.065f);
            main.maxParticles = 80;
            var emission = jet.emission;
            emission.rateOverTime = 125;
            var shape = jet.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 0;
            shape.radius = .012f;
            shape.randomDirectionAmount = 0;
            shape.sphericalDirectionAmount = 0;
            var fade = jet.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white,0),new GradientColorKey(new Color(.44f,.79f,1),.55f) },
                new[] { new GradientAlphaKey(.9f,0),new GradientAlphaKey(.52f,.25f),new GradientAlphaKey(0,1) });
            fade.color = gradient;
            var size = jet.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,.6f,1,1.8f));
            var renderer = jet.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = particleMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return jet;
        }

        void LateUpdate()
        {
            if (!visual) return;
            bool inControl = visual.animator.gameObject.activeInHierarchy && visual.view.transform.parent == visual.eye;
            bool firing = inControl && oxygen.Thrusting;
            bool canRaiseHands = firing && (!inventory || !inventory.BlocksThrustHands);
            pose = inControl ? Mathf.MoveTowards(pose,canRaiseHands ? 1 : 0,Time.deltaTime*6) : 0;
            bool viewArms = inControl && visual.IsFirstPerson && pose > .001f;
            PoseViewArm(leftView,-1,viewArms);
            PoseViewArm(rightView,1,viewArms);
            if (pose > 0)
            {
                var aim = visual.eye.forward + visual.eye.up*.16f;
                AimArm(leftUpperArm,leftForearm,leftHand,aim-visual.eye.right*.25f,pose*.82f);
                AimArm(rightUpperArm,rightForearm,rightHand,aim+visual.eye.right*.25f,pose*.82f);
            }
            var exhaust = visual.eye.forward;
            bool showExhaust = firing && (!visual.IsFirstPerson || viewArms);
            UpdateJet(leftJet,leftHand,leftForearm,leftNozzle,viewArms ? leftView : null,leftViewNozzle,exhaust,showExhaust);
            UpdateJet(rightJet,rightHand,rightForearm,rightNozzle,viewArms ? rightView : null,rightViewNozzle,exhaust,showExhaust);
            if (firing && filterMission)
            {
                if (leftJet && filterMission.TryPushWithJet(leftJet.transform.position,exhaust,playerCollider,Time.deltaTime)) return;
                if (rightJet && filterMission.TryPushWithJet(rightJet.transform.position,exhaust,playerCollider,Time.deltaTime)) return;
                filterMission.TryPushWithJet(visual.eye.position,exhaust,playerCollider,Time.deltaTime);
            }
        }

        void PoseViewArm(Transform arm, float side, bool visible)
        {
            if (!arm) return;
            arm.gameObject.SetActive(visible);
            if (!visible) return;
            float lift = Mathf.SmoothStep(0,1,pose);
            arm.localPosition = new Vector3(side*.29f,Mathf.Lerp(-.58f,-.27f,lift),.58f);
            arm.localRotation = Quaternion.Euler(6,-side*7,side*8);
        }

        static void AimArm(Transform upper, Transform forearm, Transform hand, Vector3 aim, float blend)
        {
            if (!upper || !forearm || !hand) return;
            var shoulderTurn = Quaternion.FromToRotation(forearm.position-upper.position,aim);
            upper.rotation = Quaternion.Slerp(Quaternion.identity,shoulderTurn,blend)*upper.rotation;
            var elbowTurn = Quaternion.FromToRotation(hand.position-forearm.position,aim);
            forearm.rotation = Quaternion.Slerp(Quaternion.identity,elbowTurn,blend)*forearm.rotation;
        }

        static void UpdateJet(ParticleSystem jet, Transform hand, Transform forearm, Transform nozzle,
            Transform viewArm, Vector3 viewNozzle, Vector3 exhaust, bool firing)
        {
            if (!jet) return;
            Vector3 palm = viewArm ? viewArm.TransformPoint(viewNozzle) :
                nozzle ? nozzle.position : hand.position + (hand.position-forearm.position).normalized*.052f;
            jet.transform.SetPositionAndRotation(palm + exhaust*.004f,Quaternion.LookRotation(exhaust));
            if (!firing)
            {
                if (jet.isEmitting) jet.Stop(false,ParticleSystemStopBehavior.StopEmitting);
                return;
            }
            if (!jet.isEmitting) jet.Play();
        }
    }
}
