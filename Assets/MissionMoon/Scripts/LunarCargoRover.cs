using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MissionMoon
{
    [DefaultExecutionOrder(-30)]
    public sealed class LunarCargoRover : MonoBehaviour
    {
        [SerializeField] Transform[] wheels;
        [SerializeField] Material treadMaterial;
        [SerializeField, Min(.01f)] float wheelRadius = .43f;
        [SerializeField] MeshCollider terrain;
        [SerializeField] Transform solarPanel;
        [SerializeField] Transform seat;

        readonly List<Vector3> vertices = new();
        readonly List<int> triangles = new();
        Mesh tracks;
        Transform trackRoot;
        Vector3 start, center, forward, right;
        Quaternion startRotation;
        Quaternion[] wheelRestRotations;
        Vector3[] wheelMounts;
        WheelCollider[] suspension;
        Rigidbody body;
        float velocity, markDistance;
        float throttleInput, steeringInput, contactLostTime;
        Vector3 impactVelocity;
        const float LunarGravity = 1.62f;
        const float MarkSpacing = .17f;
        const float DriveSpeed = 5f;
        bool firstPerson = true;
        float lookYaw, lookPitch;
        AstronautPlayerVisual riderVisual;
        public bool Crashed { get; private set; }
        public bool Grounded { get; private set; }
        public bool Riding { get; private set; }
        internal bool IsFirstPersonView => firstPerson;
        public Transform SolarPanel => solarPanel;
        public Vector3 CrashVelocity => Crashed ? impactVelocity : body ? body.linearVelocity : Vector3.zero;

        void Awake()
        {
            foreach (var part in GetComponentsInChildren<Transform>(true))
                if (part.name == "MM-06" || part.name == "MISSION MOON") part.gameObject.SetActive(false);
            if (!terrain || wheels == null || wheels.Length != 6 || !treadMaterial)
            {
                enabled = false;
                return;
            }

            start = center = transform.position;
            startRotation = transform.rotation;
            wheelMounts = new Vector3[wheels.Length];
            wheelRestRotations = new Quaternion[wheels.Length];
            suspension = new WheelCollider[wheels.Length];
            body = GetComponent<Rigidbody>();
            if (!body) body = gameObject.AddComponent<Rigidbody>();
            body.mass = 300;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.linearDamping = 0;
            body.angularDamping = .12f;
            body.maxAngularVelocity = 3;
            body.solverIterations = 12;
            body.solverVelocityIterations = 6;

            // These solid parts provide obstacle and rollover contacts independently of suspension.
            foreach (var mesh in GetComponentsInChildren<MeshFilter>())
            {
                if (mesh.name != "Armoured belly" && mesh.name != "Front bumper" &&
                    mesh.name != "Rear bumper" && mesh.name != "Cargo bed" &&
                    mesh.name != "Ivory electronics housing" && mesh.name != "Back frame") continue;
                var collider = mesh.gameObject.AddComponent<BoxCollider>();
                collider.center = mesh.sharedMesh.bounds.center;
                collider.size = mesh.sharedMesh.bounds.size;
            }

            for (int i = 0; i < wheels.Length; i++)
            {
                wheelMounts[i] = transform.InverseTransformPoint(wheels[i].position);
                wheelRestRotations[i] = Quaternion.Inverse(transform.rotation) * wheels[i].rotation;
                var wheel = new GameObject("Wheel suspension " + i);
                wheel.transform.SetParent(transform, false);
                wheel.transform.localPosition = wheelMounts[i] + Vector3.up * .11f;
                var contact = wheel.AddComponent<WheelCollider>();
                suspension[i] = contact;
                contact.radius = wheelRadius;
                contact.mass = 12;
                contact.suspensionDistance = .22f;
                contact.suspensionSpring = new JointSpring { spring = 1800, damper = 550, targetPosition = .5f };
                contact.forceAppPointDistance = .1f;
                var longitudinal = contact.forwardFriction;
                longitudinal.stiffness = 1.8f;
                contact.forwardFriction = longitudinal;
                var lateral = contact.sidewaysFriction;
                lateral.stiffness = 1.5f;
                contact.sidewaysFriction = lateral;
                contact.ConfigureVehicleSubsteps(5, 8, 12);
            }
            body.centerOfMass = new Vector3(0, .12f, 0);
            forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            right = Vector3.Cross(Vector3.up, forward);
        }

        public bool IsNear(Vector3 position) => enabled && !Crashed && (position - transform.position).sqrMagnitude < 10f;

        public void Board(CharacterController player, FirstPersonPlayer rig)
        {
            if (!Application.isPlaying || Crashed || !body) return;
            Riding = true;
            firstPerson = true;
            lookYaw = lookPitch = 0;
            riderVisual = rig.GetComponent<AstronautPlayerVisual>();
            riderVisual.SitInRover(seat ? seat : transform);
            player.enabled = false;
            PositionRider(player.transform);
        }

        public void Exit(CharacterController player, FirstPersonPlayer rig, Camera view)
        {
            if (!Riding) return;
            Riding = false;
            throttleInput = steeringInput = 0;
            var side = transform.position + transform.right * 2.4f;
            if (!GroundAt(side, out var ground)) side = transform.position - transform.right * 2.4f;
            if (GroundAt(side, out ground)) side = ground.point + Vector3.up * .10f;
            rig.GetComponent<AstronautPlayerVisual>().StandFromRover();
            rig.Teleport(side);
            player.enabled = true;
            rig.Begin(forward);
            view.transform.localPosition = Vector3.zero;
            view.transform.localRotation = Quaternion.identity;
        }

        public void Drive(float throttle, float steering, float deltaTime, Transform rider)
        {
            if (!Application.isPlaying || !Riding || !body) return;
            throttleInput = Mathf.Clamp(throttle, -1, 1);
            steeringInput = Mathf.Clamp(steering, -1, 1);
            PositionRider(rider);
        }

        void FixedUpdate()
        {
            if (!body || Crashed) return;
            body.AddForce(Vector3.down * LunarGravity, ForceMode.Acceleration);
            Grounded = false;
            Vector3 surfaceNormal = Vector3.zero;
            foreach (var wheel in suspension)
            {
                if (!wheel.GetGroundHit(out var contact)) continue;
                Grounded = true;
                surfaceNormal += contact.normal;
            }
            contactLostTime = Grounded ? 0 : contactLostTime + Time.fixedDeltaTime;
            var driveDirection = body.rotation * Vector3.forward;
            if (Grounded)
                driveDirection = Vector3.ProjectOnPlane(driveDirection, surfaceNormal.normalized).normalized;
            velocity = Vector3.Dot(body.linearVelocity, driveDirection);
            if (Riding && Grounded && Mathf.Abs(throttleInput) > .01f)
            {
                float desiredSpeed = throttleInput * (throttleInput < 0 ? DriveSpeed * .52f : DriveSpeed);
                float nextSpeed = Mathf.MoveTowards(velocity, desiredSpeed, 12f * Time.fixedDeltaTime);
                float slopeCompensation = LunarGravity * driveDirection.y * Time.fixedDeltaTime;
                body.linearVelocity += driveDirection * (nextSpeed - velocity + slopeCompensation);
            }
            foreach (var wheel in suspension)
            {
                // Free-rolling tyres supply steering and suspension. Ground drive controls chassis speed.
                wheel.motorTorque = 0;
                wheel.brakeTorque = Mathf.Abs(throttleInput) < .01f ? (Riding ? 12 : 30) : 0;
                wheel.steerAngle = wheel.transform.localPosition.z > .1f ? steeringInput * 30f : 0;
            }
            if (Riding && !Grounded && contactLostTime > .12f)
            {
                var localRate = transform.InverseTransformDirection(body.angularVelocity);
                var desired = new Vector3(throttleInput, 0, -steeringInput) * (65f * Mathf.Deg2Rad);
                var acceleration = Vector3.ClampMagnitude((desired - new Vector3(localRate.x, 0, localRate.z)) * 2f, 2.5f);
                body.AddRelativeTorque(acceleration, ForceMode.Acceleration);
            }

            var previous = center;
            center = body.position;
            var heading = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (heading.sqrMagnitude > .01f) forward = heading.normalized;
            right = Vector3.Cross(Vector3.up, forward);
            if (Grounded && Riding) AddTreadMarks(previous, center, velocity >= 0);
        }

        void LateUpdate()
        {
            if (!body || Crashed) return;
            for (int i = 0; i < wheels.Length; i++)
            {
                suspension[i].GetWorldPose(out var position, out var rotation);
                wheels[i].SetPositionAndRotation(position, rotation * wheelRestRotations[i]);
            }
            if (Riding && riderVisual) PositionRider(riderVisual.transform);
        }

        void OnCollisionEnter(Collision collision)
        {
            if (!Riding || Crashed || Vector3.Dot(transform.up, Vector3.up) >= .5f) return;
            impactVelocity = body.linearVelocity;
            Crashed = true;
            firstPerson = false;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
        }

        void PositionRider(Transform rider)
        {
            rider.GetComponent<AstronautPlayerVisual>().AlignRoverSeat(seat ? seat : transform);
        }

        internal void ReturnToSafeRoute(Vector3 position, Quaternion rotation, Transform rider)
        {
            // Loose delivered equipment resting in the bed must travel with the vehicle too.
            var oldPosition = transform.position;
            var turn = rotation * Quaternion.Inverse(transform.rotation);
            foreach (var mesh in GetComponentsInChildren<MeshRenderer>())
            {
                if (mesh.name != "Cargo bed") continue;
                var cargo = mesh.bounds;
                cargo.center += Vector3.up * .85f;
                cargo.Expand(new Vector3(.25f, 1.8f, .25f));
                foreach (var item in FindObjectsByType<CarryableItem>(FindObjectsSortMode.None))
                {
                    if (item.Stored || item.transform.IsChildOf(transform) || !cargo.Contains(item.transform.position)) continue;
                    var destination = position + turn * (item.transform.position - oldPosition);
                    var itemRotation = turn * item.transform.rotation;
                    item.transform.SetPositionAndRotation(destination, itemRotation);
                    var cargoBody = item.GetComponent<Rigidbody>();
                    if (!cargoBody) continue;
                    cargoBody.position = destination; cargoBody.rotation = itemRotation;
                    if (!cargoBody.isKinematic) cargoBody.linearVelocity = cargoBody.angularVelocity = Vector3.zero;
                }
                break;
            }
            throttleInput = steeringInput = contactLostTime = markDistance = velocity = 0;
            body.linearVelocity = body.angularVelocity = Vector3.zero;
            body.position = position; body.rotation = rotation;
            transform.SetPositionAndRotation(position, rotation);
            center = position;
            forward = Vector3.ProjectOnPlane(rotation * Vector3.forward, Vector3.up).normalized;
            right = Vector3.Cross(Vector3.up, forward);
            if (Riding) PositionRider(rider);
            Physics.SyncTransforms();
        }

        public void ResetDrive()
        {
            if (!body) return;
            if (Riding)
            {
                var director = FindAnyObjectByType<MoonCrashDirector>();
                if (director) Exit(director.player, director.player.GetComponent<FirstPersonPlayer>(), director.view);
            }
            var breakup = GetComponent<RoverBreakup>();
            if (breakup) breakup.ResetExplosion();
            Riding = Crashed = false;
            throttleInput = steeringInput = contactLostTime = markDistance = velocity = 0;
            impactVelocity = Vector3.zero;
            body.isKinematic = false;
            body.position = start;
            body.rotation = startRotation;
            body.linearVelocity = body.angularVelocity = Vector3.zero;
            body.ResetInertiaTensor();
            center = start;
            forward = Vector3.ProjectOnPlane(startRotation * Vector3.forward, Vector3.up).normalized;
            right = Vector3.Cross(Vector3.up, forward);
            vertices.Clear();
            triangles.Clear();
            if (tracks) tracks.Clear();
        }

        public void UpdateView(Keyboard keys)
        {
            if (keys == null) return;
            if (keys.vKey.wasPressedThisFrame) firstPerson = !firstPerson;
            var delta = Mouse.current == null ? Vector2.zero : Mouse.current.delta.ReadValue();
            lookYaw = Mathf.Clamp(lookYaw + delta.x * .095f,-100,100);
            lookPitch = Mathf.Clamp(lookPitch - delta.y * .095f,-60,65);
        }

        public void PositionCamera(Camera view)
        {
            if (riderVisual) riderVisual.body.shadowCastingMode = firstPerson
                ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
            if (firstPerson)
            {
                var origin = seat ? seat : transform;
                view.transform.SetPositionAndRotation(origin.position + origin.up * .78f + origin.forward * .12f,
                    origin.rotation * Quaternion.Euler(lookPitch,lookYaw,0));
                return;
            }
            var target = transform.position + Vector3.up * .65f;
            var offset = -forward * 5.3f + right * 1.1f + Vector3.up * 2.65f;
            if (terrain.Raycast(new Ray(target,offset.normalized),out var hit,offset.magnitude))
                offset = offset.normalized * Mathf.Max(.25f,hit.distance-.18f);
            view.transform.position = target + offset;
            view.transform.rotation = Quaternion.LookRotation(-offset,Vector3.up);
        }


        void AddTreadMarks(Vector3 before, Vector3 after, bool advancing)
        {
            float distance = Vector3.ProjectOnPlane(after-before,Vector3.up).magnitude;
            if (distance <= 0 || vertices.Count >= 32000) return;
            if (markDistance + distance < MarkSpacing)
            {
                markDistance += distance;
                return;
            }
            if (!tracks)
            {
                trackRoot = new GameObject("Rover • wheel tracks").transform;
                trackRoot.position = start;
                tracks = new Mesh { name = "Lunar tyre impressions" };
                tracks.MarkDynamic();
                trackRoot.gameObject.AddComponent<MeshFilter>().sharedMesh = tracks;
                var renderer = trackRoot.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = treadMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            float offset = MarkSpacing - markDistance;
            var axle = wheelMounts[advancing ? 0 : wheels.Length - 1];
            while (offset <= distance)
            {
                var mark = Vector3.Lerp(before,after,offset/distance) + forward * axle.z;
                AddStamp(mark - right * Mathf.Abs(axle.x));
                AddStamp(mark + right * Mathf.Abs(axle.x));
                offset += MarkSpacing;
            }
            markDistance = distance - (offset - MarkSpacing);
            tracks.SetVertices(vertices);
            tracks.SetTriangles(triangles, 0);
            tracks.RecalculateNormals();
        }

        void AddStamp(Vector3 center)
        {
            var left = right * .145f;
            var length = forward * .117f;
            if (!GroundAt(center - left, out var a) || !GroundAt(center + left, out var b) ||
                !GroundAt(center - left + length, out var c) || !GroundAt(center + left + length, out var d))
                return;

            int i = vertices.Count;
            AddPoint(a); AddPoint(b); AddPoint(c); AddPoint(d);
            triangles.Add(i); triangles.Add(i + 2); triangles.Add(i + 1);
            triangles.Add(i + 1); triangles.Add(i + 2); triangles.Add(i + 3);
        }

        void AddPoint(RaycastHit hit)
        {
            vertices.Add(hit.point + hit.normal * .013f - trackRoot.position);
        }

        bool GroundAt(Vector3 point, out RaycastHit hit)
        {
            return terrain.Raycast(new Ray(point + Vector3.up * 7f, Vector3.down), out hit, 16f);
        }

        void OnDestroy()
        {
            if (trackRoot) Destroy(trackRoot.gameObject);
            if (tracks) Destroy(tracks);
        }
    }
}
