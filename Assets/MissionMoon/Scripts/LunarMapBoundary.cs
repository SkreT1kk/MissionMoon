using TMPro;
using UnityEngine;

namespace MissionMoon
{
    [DefaultExecutionOrder(500)]
    public sealed class LunarMapBoundary : MonoBehaviour
    {
        MoonCrashDirector director;
        MeshCollider ground;
        LunarCargoRover rover;
        Bounds bounds;
        Vector3 safePlayer, safeRover;
        Quaternion safeRotation;
        bool safe, safeVehicle;
        float remaining = 10, transition = -1, nextNotice;
        CanvasGroup banner;
        TextMeshProUGUI warning;
        UnityEngine.UI.Image veil, blackout;
        ParticleSystem dust;
        Material dustMaterial;
        GameObject scenery;

        void Start()
        {
            director = GetComponent<MoonCrashDirector>();
            rover = FindAnyObjectByType<LunarCargoRover>();
            foreach (var c in FindObjectsByType<MeshCollider>(FindObjectsSortMode.None))
                if (c.sharedMesh && (c.name == "Moon • crater field" || c.sharedMesh.name == "Lunar crater field"))
                { ground = c; break; }
            if (!ground || !director) { enabled = false; return; }
            bounds = ground.bounds;
            BuildRim();
            BuildUI();
            BuildDust();
        }

        float Edge(Vector3 p) => Mathf.Min(p.x - bounds.min.x, bounds.max.x - p.x,
            p.z - bounds.min.z, bounds.max.z - p.z);

        void Update()
        {
            if (!director || !ground || !banner) return;
            var departure = director.GetComponent<ShipDeparture>();
            if (!director.InControl || director.PlayerFailed || MissionIntroSequence.Running || (departure && departure.Active))
            { banner.alpha = 0; veil.color = Color.clear; blackout.color = Color.clear; SetDust(0); return; }
            if (PauseMenu.IsPaused) return;
            bool riding = rover && rover.Riding && !rover.Crashed;
            var point = riding ? rover.transform.position : director.player.transform.position;
            float edge = Edge(point);
            if (transition >= 0)
            {
                transition += Time.deltaTime;
                blackout.color = new Color(0, 0, 0, transition < .3f ? transition / .3f : 1 - (transition - .3f) / .45f);
                if (transition >= .3f && transition - Time.deltaTime < .3f) Return(riding);
                if (transition >= .75f) { transition = -1; blackout.color = Color.clear; }
                return;
            }
            if (edge > 125 && (riding ? rover.Grounded : director.player.isGrounded))
            {
                safePlayer = director.player.transform.position; safe = true;
                if (riding) { safeRover = rover.transform.position; safeRotation = rover.transform.rotation; safeVehicle = true; }
            }
            float strength = Mathf.Clamp01((110 - edge) / 80);
            SetDust(strength);
            veil.color = new Color(.43f, .40f, .34f, strength * .56f);
            banner.alpha = edge < 110 ? 1 : 0;
            if (edge >= 85)
            {
                remaining = 10;
                warning.text = "ВПЕРЕДИ НЕСТАБИЛЬНЫЙ ГРУНТ\nПокиньте опасную зону";
            }
            else
            {
                remaining = Mathf.Max(0, remaining - Time.deltaTime);
                warning.text = $"ОПАСНАЯ ЗОНА · ВОЗВРАТ ЧЕРЕЗ {Mathf.CeilToInt(remaining):00}\nРазвернитесь и вернитесь на безопасный маршрут";
                // A fast oxygen flight must not pass the physical end while the timer is running.
                if (remaining <= 0 || edge < 8) transition = 0;
            }
            if (edge < 110 && Time.time >= nextNotice)
            {
                director.GetComponent<LunarEconomy>()?.Notify("Впереди нестабильный грунт. Покиньте опасную зону");
                nextNotice = Time.time + 12;
            }
        }

        void Return(bool riding)
        {
            if (riding)
            {
                Vector3 destination = safeVehicle ? safeRover : director.spawn.position + new Vector3(10, 0, 10);
                destination = Surface(destination) + Vector3.up * .8f;
                var rotation = safeVehicle ? safeRotation : Quaternion.identity;
                rotation = Quaternion.Euler(0, rotation.eulerAngles.y, 0);
                rover.ReturnToSafeRoute(destination, rotation, director.player.transform);
            }
            else director.player.GetComponent<FirstPersonPlayer>().Teleport(safe ? safePlayer + Vector3.up * .1f : director.spawn.position + Vector3.up * .1f);
            remaining = 10; banner.alpha = 0; veil.color = Color.clear; SetDust(0);
            director.GetComponent<LunarEconomy>()?.Notify("Аварийный возврат на безопасный маршрут");
        }

        Vector3 Surface(Vector3 point)
        {
            return ground.Raycast(new Ray(new Vector3(point.x, bounds.max.y + 100, point.z), Vector3.down), out var hit, 500)
                ? hit.point : point;
        }

        void BuildRim()
        {
            MeshFilter template = null;
            foreach (var mesh in FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
                if (mesh.name.Contains("Basalt") && mesh.name.EndsWith("LOD1") && mesh.GetComponent<MeshRenderer>())
                { template = mesh; break; }
            if (!template) return;
            scenery = new GameObject("Map perimeter • impassable cliffs");
            var random = new System.Random(9417);
            for (int side = 0; side < 4; side++)
            for (float t = 0; t <= 1; t += 1f / 36)
            {
                float x = Mathf.Lerp(bounds.min.x + 16, bounds.max.x - 16, t);
                float z = side < 2 ? (side == 0 ? bounds.min.z + 16 : bounds.max.z - 16) : x;
                if (side >= 2) x = side == 2 ? bounds.min.x + 16 : bounds.max.x - 16;
                var rock = new GameObject("Boundary cliff", typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider));
                rock.transform.SetParent(scenery.transform, false);
                rock.GetComponent<MeshFilter>().sharedMesh = template.sharedMesh;
                var renderer = rock.GetComponent<MeshRenderer>(); renderer.sharedMaterials = template.GetComponent<MeshRenderer>().sharedMaterials;
                rock.transform.rotation = Quaternion.Euler(0, (float)random.NextDouble() * 360, 0) * template.transform.rotation;
                rock.transform.localScale = template.transform.lossyScale;
                float height = 24 + (float)random.NextDouble() * 17;
                rock.transform.localScale *= height / Mathf.Max(.01f, renderer.bounds.size.y);
                var location = Surface(new Vector3(x, 0, z));
                rock.transform.position += location - new Vector3(renderer.bounds.center.x, renderer.bounds.min.y + height * .12f, renderer.bounds.center.z);
                var collider = rock.GetComponent<BoxCollider>(); collider.center = template.sharedMesh.bounds.center; collider.size = template.sharedMesh.bounds.size;
                rock.isStatic = true;
            }
        }

        void BuildUI()
        {
            var canvas = new GameObject("Map boundary warning", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
            canvas.transform.SetParent(transform, false);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.GetComponent<Canvas>().sortingOrder = 75;
            var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>(); scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
            veil = Image("Boundary dust haze", canvas.transform);
            var panel = new GameObject("Boundary warning plate", typeof(RectTransform), typeof(CanvasGroup), typeof(HudPlateGraphic));
            var rect = panel.GetComponent<RectTransform>(); rect.SetParent(canvas.transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1); rect.pivot = new Vector2(.5f, 1);
            rect.anchoredPosition = new Vector2(0, -250); rect.sizeDelta = new Vector2(920, 112);
            panel.GetComponent<HudPlateGraphic>().color = new Color(.075f, .055f, .035f, .95f);
            panel.GetComponent<HudPlateGraphic>().raycastTarget = false;
            banner = panel.GetComponent<CanvasGroup>(); banner.alpha = 0; banner.blocksRaycasts = false;
            warning = new GameObject("Boundary countdown", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            var r = warning.rectTransform; r.SetParent(rect, false); r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(24, 14); r.offsetMax = new Vector2(-24, -14);
            warning.font = director.status.font; warning.fontSize = 25; warning.alignment = TextAlignmentOptions.Center;
            warning.color = new Color32(255, 191, 105, 255); warning.raycastTarget = false;
            blackout = Image("Emergency return fade", canvas.transform);
        }

        static UnityEngine.UI.Image Image(string name, Transform parent)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<UnityEngine.UI.Image>();
            var r = image.rectTransform; r.SetParent(parent, false); r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            image.color = Color.clear; image.raycastTarget = false; return image;
        }

        void BuildDust()
        {
            var go = new GameObject("Boundary blowing dust"); go.transform.SetParent(transform, false);
            dust = go.AddComponent<ParticleSystem>(); dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = dust.main; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 2; main.startSpeed = 8; main.startSize = new ParticleSystem.MinMaxCurve(.5f, 2);
            main.startColor = new Color(.61f, .59f, .54f, .12f); main.maxParticles = 600;
            var shape = dust.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(30, 10, 3);
            var emission = dust.emission; emission.rateOverTime = 0;
            dustMaterial = new Material(director.dust.GetComponent<ParticleSystemRenderer>().sharedMaterial);
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = dustMaterial;
            dust.Play();
        }

        void SetDust(float strength)
        {
            if (!dust) return;
            dust.transform.SetPositionAndRotation(director.view.transform.position - Vector3.right * 12, Quaternion.LookRotation(Vector3.right));
            var emission = dust.emission; emission.rateOverTime = strength * 230;
            if (strength <= 0) dust.Clear();
        }

        void OnDestroy()
        {
            if (scenery) Destroy(scenery);
            if (dustMaterial) Destroy(dustMaterial);
        }
    }
}
