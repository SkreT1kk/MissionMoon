using System.Linq;
using UnityEngine;

namespace MissionMoon
{
    public enum PowerPortDirection { Input, Output }

    public sealed class PowerPort : MonoBehaviour
    {
        public PowerDevice device;
        public PowerPortDirection direction;
        public string displayName;
        public Transform anchor, outward;
        public PowerCable Cable { get; internal set; }
        Renderer[] lamps;
        MaterialPropertyBlock properties;
        public Vector3 Position => anchor ? anchor.position : transform.position;
        public Vector3 Outward => outward && anchor ? (outward.position - anchor.position).normalized : -transform.forward;
        public bool Available => device && device.isActiveAndEnabled && isActiveAndEnabled;

        internal void Initialize(PowerDevice owner, PowerPortDirection flow, string title)
        {
            device = owner;
            direction = flow;
            displayName = title;
            var transforms = GetComponentsInChildren<Transform>(true);
            anchor = transforms.FirstOrDefault(t => t.name == "SocketConnect") ?? transform;
            outward = transforms.FirstOrDefault(t => t.name == "SocketOutward");
            lamps = GetComponentsInChildren<Renderer>(true).Where(r => r.sharedMaterials.Any(m => m && m.name.Contains("Signal"))).ToArray();
            var trigger = new GameObject("Port aim target");
            trigger.transform.SetParent(transform, false);
            trigger.transform.position = Position + Outward * .035f;
            var sphere = trigger.AddComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = .10f;
        }

        internal void SetIndicator(Color? highlight = null)
        {
            if (lamps == null) lamps = GetComponentsInChildren<Renderer>(true).Where(r => r.sharedMaterials.Any(m => m && m.name.Contains("Signal"))).ToArray();
            Color color = highlight ?? (device && device.Powered ? new Color(.35f, 1, .74f) : new Color(.32f, .38f, .38f));
            properties ??= new MaterialPropertyBlock();
            foreach (var lamp in lamps)
            {
                lamp.GetPropertyBlock(properties);
                properties.SetColor("_BaseColor", color);
                properties.SetColor("_EmissionColor", color * 1.2f);
                lamp.SetPropertyBlock(properties);
            }
        }
    }
}
