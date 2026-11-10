using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace MissionMoon
{
    // Flight is evaluated on the same clock as the physical delivery.
    public sealed class SaucerCourierVisual : MonoBehaviour
    {
        const float JumpSeconds = .14f;
        Transform model, beam;
        AnimationClip effects;
        Camera view;
        Vector3 incoming, outgoing;
        Renderer skyFlash, nearFlash;
        LineRenderer streak;
        Light cargoLight;
        Mesh flashMesh;
        MaterialPropertyBlock properties;
        float beamLength = 2.5f;
        float hoverHeight;
        AudioSource propulsion;

        internal void Initialize(Transform housing, AnimationClip authoredEffects, Material warpMaterial, Camera camera, Vector3 site, float height)
        {
            hoverHeight = Mathf.Max(4, height);
            propulsion = GameAudio.CourierEngine(transform);
            model = housing;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
                if (renderer.name.StartsWith("Supply parcel", System.StringComparison.Ordinal) ||
                    renderer.name.StartsWith("Supply canister", System.StringComparison.Ordinal))
                    renderer.forceRenderingOff = true;
            effects = authoredEffects;
            view = camera;
            beam = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith("CARGO_LIGHT"));
            if (effects)
            {
                effects.SampleAnimation(model.gameObject, 2.2f);
                if (beam)
                {
                    var renderers = beam.GetComponentsInChildren<Renderer>(true);
                    if (renderers.Length > 0) beamLength = Mathf.Max(.1f, beam.position.y - renderers.Min(r => r.bounds.min.y));
                }
            }
            Vector3 forward = Vector3.ProjectOnPlane(site - camera.transform.position, Vector3.up).normalized;
            if (forward.sqrMagnitude < .1f) forward = Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            incoming = forward * 80 - right * 36 + Vector3.up * 45;
            outgoing = forward * 110 + right * 48 + Vector3.up * 60;

            if (warpMaterial)
            {
                flashMesh = new Mesh { name = "Warp flash quad" };
                flashMesh.vertices = new[] { new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0), new Vector3(.5f, .5f, 0), new Vector3(-.5f, .5f, 0) };
                flashMesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
                flashMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                flashMesh.RecalculateBounds();
                skyFlash = MakeFlash("Warp sky blink", warpMaterial);
                nearFlash = MakeFlash("Warp arrival flash", warpMaterial);
                var trail = new GameObject("Warp light streak");
                trail.transform.SetParent(transform, false);
                streak = trail.AddComponent<LineRenderer>();
                streak.sharedMaterial = warpMaterial;
                streak.useWorldSpace = true;
                streak.positionCount = 2;
                streak.widthMultiplier = .24f;
                streak.numCapVertices = 4;
                streak.shadowCastingMode = ShadowCastingMode.Off;
                streak.receiveShadows = false;
                streak.enabled = false;
            }
            var lamp = new GameObject("Cargo beam illumination");
            lamp.transform.SetParent(transform, false);
            cargoLight = lamp.AddComponent<Light>();
            cargoLight.type = LightType.Spot;
            cargoLight.color = new Color(.35f, .8f, 1);
            cargoLight.spotAngle = 2 * Mathf.Atan(1.5f / Mathf.Max(1, hoverHeight - 1.13f)) * Mathf.Rad2Deg;
            cargoLight.range = hoverHeight + 2;
            cargoLight.shadows = LightShadows.None;
            cargoLight.enabled = false;
            model.gameObject.SetActive(false);
        }

        Renderer MakeFlash(string name, Material material)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = flashMesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return renderer;
        }

        internal bool Evaluate(float age, float dropAt, Vector3 site)
        {
            float arrivalAt = dropAt - 3;
            float departureAt = dropAt + 2.5f;
            Vector3 hover = site + Vector3.up * hoverHeight;
            Vector3 start = hover + incoming;
            Vector3 end = hover + outgoing;
            float arrival = age - arrivalAt;
            float departure = age - departureAt;
            bool visible = arrival >= 0 && departure < JumpSeconds;
            model.gameObject.SetActive(visible);
            if (propulsion)
            {
                propulsion.volume = visible ? .24f : 0;
                if (visible && !propulsion.isPlaying) propulsion.Play();
                else if (!visible && propulsion.isPlaying) propulsion.Stop();
            }
            if (visible)
            {
                if (arrival < JumpSeconds)
                    transform.position = Vector3.Lerp(start, hover, 1 - Mathf.Pow(1 - Mathf.Clamp01(arrival / JumpSeconds), 3));
                else if (departure >= 0)
                    transform.position = Vector3.Lerp(hover, end, Mathf.Pow(Mathf.Clamp01(departure / JumpSeconds), 2));
                else
                    transform.position = hover + Vector3.up * (Mathf.Sin(age * 2) * .06f);
                transform.rotation = Quaternion.Euler(0, age * 18, 0);

                // The original clip opens its iris/rays at 0–2 s and closes at 3.5–5 s.
                float localTime = age < dropAt - 1 ? Mathf.Lerp(0, 2, Mathf.InverseLerp(arrivalAt + JumpSeconds, dropAt - 1, age))
                    : age < dropAt + 1 ? Mathf.Lerp(2, 3.4f, Mathf.InverseLerp(dropAt - 1, dropAt + 1, age))
                    : Mathf.Lerp(3.4f, 5, Mathf.InverseLerp(dropAt + 1, departureAt, age));
                if (effects) effects.SampleAnimation(model.gameObject, localTime);
                if (beam)
                {
                    var scale = beam.localScale;
                    float opening = Mathf.Clamp01(scale.x);
                    scale.z *= Mathf.Max(.1f, beam.position.y - site.y) / beamLength;
                    beam.localScale = scale;
                    cargoLight.transform.SetPositionAndRotation(beam.position, Quaternion.LookRotation(Vector3.down));
                    cargoLight.intensity = 5 * Mathf.Pow(hoverHeight / 6, 2) * opening;
                    cargoLight.enabled = opening > .01f;
                }
            }
            else cargoLight.enabled = false;

            if (skyFlash)
            {
                bool leaving = departure >= 0;
                ShowFlash(skyFlash, leaving ? end : start, leaving ? departure - JumpSeconds : arrival, .5f, 9);
                ShowFlash(nearFlash, hover, leaving ? departure : arrival - JumpSeconds, .3f, 4);
                float jumpAge = leaving ? departure : arrival;
                streak.enabled = jumpAge >= 0 && jumpAge < .23f;
                if (streak.enabled)
                {
                    streak.SetPosition(0, leaving ? hover : start);
                    streak.SetPosition(1, leaving ? end : hover);
                    SetLight(streak, 0, (1 - jumpAge / .23f) * .8f);
                }
            }
            return age >= departureAt + .75f;
        }

        void ShowFlash(Renderer renderer, Vector3 position, float age, float duration, float size)
        {
            renderer.enabled = age >= 0 && age < duration;
            if (!renderer.enabled) return;
            float t = age / duration;
            renderer.transform.SetPositionAndRotation(position, view.transform.rotation);
            renderer.transform.localScale = Vector3.one * size * Mathf.Lerp(.55f, 1.3f, t);
            SetLight(renderer, 1, Mathf.Pow(1 - t, 2));
        }

        void SetLight(Renderer renderer, float flare, float alpha)
        {
            properties ??= new MaterialPropertyBlock();
            properties.Clear();
            properties.SetFloat("_Flare", flare);
            properties.SetColor("_BaseColor", new Color(.65f, .9f, 1.5f, alpha));
            renderer.SetPropertyBlock(properties);
        }

        void OnDestroy()
        {
            if (flashMesh) Destroy(flashMesh);
        }
    }
}
