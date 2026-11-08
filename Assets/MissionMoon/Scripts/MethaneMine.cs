using UnityEngine;
using UnityEngine.InputSystem;

namespace MissionMoon
{
    /// <summary>The mine's extraction and oxygen pockets share the existing portable tanks.</summary>
    [DefaultExecutionOrder(-20)]
    public sealed class MethaneMine : MonoBehaviour
    {
        public MoonCrashDirector director;
        public Mesh sourceTerrainMesh;
        [Min(1)] public float depth = 32;
        [Min(1)] public float lakeRadius = 4.5f;
        [Min(1)] public float safeRadius = 22;
        public Vector3[] passageFloor = System.Array.Empty<Vector3>();
        public CaveRubbleBarrier rubble;
        [Min(.1f)] public float fillSeconds = 3;
        [Min(1)] public float pocketCapacity = 160;
        [Min(1)] public float pocketRespawnSeconds = 12;
        public Transform[] oxygenPockets = System.Array.Empty<Transform>();
        float[] gas, respawn;
        Vector3[] pocketPositions, pocketScales;
        OxygenReserve reserve;
        RightHandInventory inventory;
        string oxygenHint;
        public float BottomY => transform.position.y - depth;
        public float LakeY => BottomY + .25f;
        public string Hint { get; private set; }
        public bool Filling { get; private set; }

        void Awake()
        {
            if (!director) director = FindAnyObjectByType<MoonCrashDirector>();
            reserve = director.player.GetComponent<OxygenReserve>();
            inventory = director.player.GetComponent<RightHandInventory>();
            oxygenPockets = System.Array.FindAll(oxygenPockets ?? System.Array.Empty<Transform>(), pocket => pocket);
            pocketPositions = new Vector3[oxygenPockets.Length];
            pocketScales = new Vector3[oxygenPockets.Length];
            gas = new float[oxygenPockets.Length];
            respawn = new float[oxygenPockets.Length];
            for (int i = 0; i < oxygenPockets.Length; i++)
            {
                pocketPositions[i] = oxygenPockets[i].localPosition;
                pocketScales[i] = oxygenPockets[i].localScale;
            }
            ResetState();
        }

        public void ResetState()
        {
            foreach (var barrier in GetComponentsInChildren<CaveRubbleBarrier>(true)) barrier.ResetState();
            Filling = false;
            Hint = oxygenHint = "";
            if (gas == null) return;
            for (int i = 0; i < gas.Length; i++)
            {
                if (!oxygenPockets[i]) continue;
                gas[i] = pocketCapacity;
                respawn[i] = 0;
                oxygenPockets[i].gameObject.SetActive(true);
                oxygenPockets[i].localPosition = pocketPositions[i];
                oxygenPockets[i].localScale = pocketScales[i];
            }
        }

        public bool ContainsSafeDepth(Vector3 point)
        {
            var delta = point - transform.position;
            return delta.x * delta.x + delta.z * delta.z < safeRadius * safeRadius && point.y >= BottomY - 4;
        }

        public bool NearLake(Vector3 point)
        {
            var delta = point - transform.position;
            return delta.x * delta.x + delta.z * delta.z <= (lakeRadius + 1.4f) * (lakeRadius + 1.4f)
                && point.y >= BottomY - .4f && point.y <= LakeY + 1.5f;
        }

        // Called before the generic E action, so extraction never also spends a tank in the same frame.
        internal bool ProcessInput(Keyboard keys, bool allowed)
        {
            Filling = false;
            Hint = allowed ? oxygenHint : "";
            if (!allowed || !NearLake(director.player.transform.position)) return false;
            var item = inventory.VisibleItem;
            if (!item || item.supplyItem != SupplyItemId.MethaneTank)
            {
                Hint = "ОЗЕРО CH4 · ВОЗЬМИ ПУСТОЙ МЕТАНОВЫЙ БАЛЛОН";
                return false;
            }
            if (item.charge >= .9999f)
            {
                Hint = "БАЛЛОН CH4 ЗАПОЛНЕН";
                return true;
            }
            if (keys != null && keys.eKey.isPressed)
            {
                director.player.GetComponent<AstronautPlayerVisual>().ForceFirstPerson();
                var oldModel = item.model;
                item.SetCharge(item.charge + Time.deltaTime / Mathf.Max(.1f, fillSeconds));
                if (oldModel != item.model) inventory.RefreshHeldVisual();
                Filling = true;
            }
            Hint = item.charge >= .9999f ? "БАЛЛОН CH4 ЗАПОЛНЕН" :
                $"УДЕРЖИВАЙ E — НАБРАТЬ МЕТАН · {item.charge * 100:0}%";
            return true;
        }

        void Update()
        {
            oxygenHint = "";
            if (!director || !director.InControl) return;
            float dt = Time.deltaTime;
            var bodyCenter = director.player.transform.TransformPoint(director.player.center);
            var held = inventory.VisibleItem;
            for (int i = 0; i < oxygenPockets.Length; i++)
            {
                var pocket = oxygenPockets[i];
                if (!pocket) continue;
                if (gas[i] <= .001f)
                {
                    respawn[i] -= dt;
                    if (respawn[i] > 0) continue;
                    gas[i] = pocketCapacity;
                    pocket.gameObject.SetActive(true);
                }
                pocket.localPosition = pocketPositions[i];
                float fraction = gas[i] / Mathf.Max(1, pocketCapacity);
                pocket.localScale = pocketScales[i] * (.92f + .08f * fraction + Mathf.Sin(Time.time * 1.5f + i) * .012f);
                if ((bodyCenter - pocket.position).sqrMagnitude > 1.65f * 1.65f) continue;
                float suitAmount = Mathf.Min(Mathf.Max(0, reserve.capacity - reserve.Amount), 20 * dt, gas[i]);
                reserve.AddReserve(suitAmount);
                gas[i] -= suitAmount;
                if (held && held.supplyItem == SupplyItemId.OxygenTank && held.charge < 1)
                {
                    float tankAmount = Mathf.Min((1 - held.charge) * reserve.capacity, 25 * dt, gas[i]);
                    if (tankAmount > 0)
                    {
                        var oldModel = held.model;
                        held.SetCharge(held.charge + tankAmount / reserve.capacity);
                        gas[i] -= tankAmount;
                        if (oldModel != held.model) inventory.RefreshHeldVisual();
                    }
                }
                oxygenHint = held && held.supplyItem == SupplyItemId.OxygenTank
                    ? $"ПУЗЫРЬ O2 · БАЛЛОН {held.charge * 100:0}% · ЗАПАС ПУЗЫРЯ {gas[i] / pocketCapacity * 100:0}%"
                    : "ПУЗЫРЬ O2 · КИСЛОРОД ПОПОЛНЯЕТСЯ · ВОЗЬМИ БАЛЛОН ДЛЯ ЗАПРАВКИ";
                if (gas[i] <= .001f)
                {
                    gas[i] = 0;
                    respawn[i] = pocketRespawnSeconds;
                    pocket.gameObject.SetActive(false);
                }
            }
        }
    }
}
