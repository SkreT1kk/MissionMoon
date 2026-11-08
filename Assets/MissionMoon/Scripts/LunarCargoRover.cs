using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MissionMoon
{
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
        Vector3[] wheelMounts;
        Quaternion[] wheelRestRotations;
        float wheelAngle, velocity, markDistance, verticalSpeed;
        Vector2 airTurnRate;
        const float AirTurnSpeed = 95f;
        const float AirTurnResponse = 3f;
        const float LunarGravity = 1.62f;
        public bool Crashed { get; private set; }
        public bool Grounded { get; private set; } = true;
        const float MarkSpacing = .17f;
        const float DriveSpeed = 5f;
        bool firstPerson = true;
        float lookYaw, lookPitch;
        AstronautPlayerVisual riderVisual;
        public bool Riding { get; private set; }
        public Transform SolarPanel => solarPanel;
        public Vector3 CrashVelocity => forward * velocity + Vector3.up * verticalSpeed;

        void Start()
        {
            if (!terrain || wheels == null || wheels.Length != 6 || !treadMaterial)
            {
                enabled = false;
                return;
            }

            start = center = transform.position;
            startRotation = transform.rotation;
            wheelMounts = new Vector3[wheels.Length];
            wheelRestRotations = new Quaternion[wheels.Length];
            for (int i = 0; i < wheels.Length; i++)
            {
                wheelMounts[i] = transform.InverseTransformPoint(wheels[i].position);
                wheelRestRotations[i] = Quaternion.Inverse(transform.rotation) * wheels[i].rotation;
            }
            SettleRover();
        }

        public bool IsNear(Vector3 position) => enabled && !Crashed && (position-transform.position).sqrMagnitude < 10f;

        public void Board(CharacterController player, FirstPersonPlayer rig)
        {
            Riding = true;
            firstPerson = true;
            lookYaw = lookPitch = 0;
            riderVisual = rig.GetComponent<AstronautPlayerVisual>();
            rig.GetComponent<AstronautPlayerVisual>().SitInRover(seat ? seat : transform);
            player.enabled = false;
            PositionRider(player.transform);
        }

        public void Exit(CharacterController player, FirstPersonPlayer rig, Camera view)
        {
            if (!Riding) return;
            Riding = false;
            velocity = 0;
            var side = transform.position + transform.right * 1.85f;
            if (!GroundAt(side, out var ground)) side = transform.position - transform.right * 1.85f;
            if (GroundAt(side, out ground)) side = ground.point + Vector3.up * .10f;
            rig.GetComponent<AstronautPlayerVisual>().StandFromRover();
            rig.Teleport(side);
            player.enabled = true;
            rig.Begin(Crashed ? forward : transform.forward);
            view.transform.localPosition = Vector3.zero;
            view.transform.localRotation = Quaternion.identity;
        }

        public void Drive(float throttle, float steering, float deltaTime, Transform rider)
        {
            if (!Riding || deltaTime <= 0) return;
            bool wasGrounded = Grounded;
            if (Grounded)
            {
                velocity = Mathf.MoveTowards(velocity, throttle * (throttle < 0 ? DriveSpeed * .52f : DriveSpeed), deltaTime * 4.2f);
                forward = Quaternion.AngleAxis(steering * 62f * deltaTime * Mathf.Clamp(velocity/2f,-1f,1f),Vector3.up) * forward;
            }
            var before = center;
            var target = center + forward * (velocity * deltaTime);
            if (!GroundAt(target,out var hit) || (Grounded && hit.normal.y < .65f))
            {
                velocity = 0;
                target = center;
                if (!GroundAt(target,out hit)) return;
            }

            float support = hit.point.y + wheelRadius;
            verticalSpeed -= LunarGravity * deltaTime;
            float predicted = center.y + verticalSpeed * deltaTime;
            Grounded = predicted <= support + .006f;
            if (Grounded)
            {
                verticalSpeed = wasGrounded ? Mathf.Clamp((support - center.y) / deltaTime,-1.25f,1.25f) : 0f;
                target.y = support;
            }
            else target.y = predicted;
            center = target;
            if (Grounded) wheelAngle += velocity * deltaTime / wheelRadius * Mathf.Rad2Deg;
            if (Grounded && !wasGrounded && Vector3.Dot(transform.up, hit.normal) < .5f)
            {
                Crashed = true;
                firstPerson = false;
                PoseRover(transform.rotation);
                PositionRider(rider);
                return;
            }

            Quaternion rotation;
            if (Grounded)
            {
                airTurnRate = Vector2.zero;
                rotation = Quaternion.Slerp(transform.rotation, GroundRotation(hit.normal),
                    1 - Mathf.Exp(-deltaTime * 9f));
            }
            else
            {
                var desiredRate = new Vector2(throttle, -steering) * AirTurnSpeed;
                airTurnRate = Vector2.Lerp(airTurnRate, desiredRate, 1 - Mathf.Exp(-AirTurnResponse * deltaTime));
                rotation = transform.rotation * Quaternion.Euler(
                    airTurnRate.x * deltaTime, 0f, airTurnRate.y * deltaTime);
            }
            PoseRover(rotation);
            if (Grounded && wasGrounded) AddTreadMarks(before, center, velocity >= 0);
            PositionRider(rider);
        }

        void PositionRider(Transform rider)
        {
            rider.GetComponent<AstronautPlayerVisual>().AlignRoverSeat(seat ? seat : transform);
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

        public void ResetDrive()
        {
            var breakup=GetComponent<RoverBreakup>();
            if(breakup)breakup.ResetExplosion();
            if (wheelMounts == null) return;
            Crashed = false;
            center = start;
            transform.rotation = startRotation;
            wheelAngle = velocity = markDistance = verticalSpeed = 0;
            vertices.Clear();
            triangles.Clear();
            if (tracks) tracks.Clear();
            SettleRover();
        }

        void SettleRover()
        {
            if (!GroundAt(center,out var ground)) return;
            center = ground.point + Vector3.up * wheelRadius;
            forward = Vector3.ProjectOnPlane(transform.forward,Vector3.up).normalized;
            Grounded = true;
            airTurnRate = Vector2.zero;
            PoseRover(GroundRotation(ground.normal));
        }

        Quaternion GroundRotation(Vector3 up) =>
            Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, up), up);

        void PoseRover(Quaternion rotation)
        {
            right = Vector3.Cross(Vector3.up,forward);
            transform.SetPositionAndRotation(center, rotation);
            for (int i = 0; i < wheels.Length; i++)
            {
                var mount = transform.TransformPoint(wheelMounts[i]);
                float travel = 0;
                if (Grounded && GroundAt(mount,out var contact))
                    travel = Mathf.Clamp(contact.point.y + wheelRadius - mount.y,-.12f,.08f);
                wheels[i].position = mount + Vector3.up * travel;
                wheels[i].rotation = transform.rotation * Quaternion.AngleAxis(wheelAngle,Vector3.right) * wheelRestRotations[i];
            }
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
