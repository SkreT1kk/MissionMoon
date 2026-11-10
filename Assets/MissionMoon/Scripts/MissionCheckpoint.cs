using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MissionMoon
{
    public sealed class MissionCheckpoint : MonoBehaviour
    {
        [Serializable] public sealed class Pose
        {
            public Vector3 position; public Quaternion rotation;
            public Pose(Transform t) { position = t.position; rotation = t.rotation; }
        }
        [Serializable] public sealed class Item
        {
            public SupplyItemId kind; public IronMaterial material; public string name;
            public float charge; public Pose pose; public int slot = -1, station = -1, dock = -1;
            public bool drillBattery;
        }
        [Serializable] public sealed class Structure
        {
            public SupplyItemId kind; public Pose pose; public float energy, remaining; public bool boosted;
        }
        [Serializable] public sealed class Wire { public int from, to, output, input; }
        [Serializable] public sealed class Rock { public string path; public int hits; }
        [Serializable] public sealed class Save
        {
            public int version = 1, nextMission, ore, ingots, totalIngots;
            public string scene; public bool[] flags, repairs;
            public float daylightPhase;
            public bool filterCarrying, filterInstalled, panelCarrying, panelInstalled, fueled, finalCheck;
            public Pose filter, panel, loosePanel, rover;
            public SupplyItemId undelivered;
            public Item[] items; public Structure[] structures; public Wire[] wires; public Rock[] oreRocks, caveRocks;
        }

        MoonCrashDirector director;
        bool restoring, busy, loading;
        internal bool Restoring => restoring;
        int savedStage = 1;
        float failedAt = -1, retryAt;
        bool defeatMenuShown;
        internal static string TestSavePath;
        static bool skipLoadOnce;
        internal static string SavePath => TestSavePath ?? Path.Combine(Application.persistentDataPath, "mission-checkpoint.json");
        internal const string MissionScenePath = "Assets/MissionMoon/Scenes/MoonCrash_Intro.unity";

        static bool HasValidHeader(Save save) => save != null && save.version == 1 &&
            save.scene == MissionScenePath && save.nextMission >= 2 && save.nextMission <= 13 &&
            save.flags != null && save.flags.Length == 9 && save.items != null && save.structures != null &&
            save.repairs != null && save.repairs.Length == 5 &&
            save.filter != null && save.panel != null && save.loosePanel != null;

        internal static bool TryGetResumeScene(out int buildIndex)
        {
            buildIndex = -1;
            try
            {
                if (!File.Exists(SavePath)) return false;
                var save = JsonUtility.FromJson<Save>(File.ReadAllText(SavePath));
                if (!HasValidHeader(save)) return false;
                buildIndex = SceneUtility.GetBuildIndexByScenePath(save.scene);
                return buildIndex >= 0;
            }
            catch (Exception) { return false; }
        }

        internal static void ClearSavedGame()
        {
            // Clear the old run before starting, so dying before the first task cannot restore it.
            foreach (string path in new[] { SavePath + ".tmp", SavePath + ".bak", SavePath })
                if (File.Exists(path)) File.Delete(path);
        }

        public void Initialize(MoonCrashDirector owner)
        {
            director = owner;
            if (skipLoadOnce) { skipLoadOnce = false; return; }
            if (!File.Exists(SavePath)) return;
            try
            {
                var save = JsonUtility.FromJson<Save>(File.ReadAllText(SavePath));
                if (!HasValidHeader(save) || save.scene != gameObject.scene.path)
                    throw new InvalidDataException("Checkpoint format or scene mismatch");
                var catalog = director.GetComponent<LunarEconomy>().Catalog;
                foreach (var record in save.structures)
                    if (record == null || record.pose == null || catalog.Find(record.kind) == null || !catalog.Find(record.kind).Placeable)
                        throw new InvalidDataException("Unknown saved equipment");
                foreach (var record in save.items)
                    if (record == null || record.pose == null || (record.kind != SupplyItemId.None && catalog.Find(record.kind) == null))
                        throw new InvalidDataException("Unknown saved item");
                restoring = true;
                StartCoroutine(RestoreSafely(save));
            }
            catch (Exception e) { Debug.LogWarning("Не удалось загрузить сохранение: " + e.Message); }
        }

        IEnumerator RestoreSafely(Save save)
        {
            var routine = Restore(save);
            while (true)
            {
                bool next;
                try { next = routine.MoveNext(); }
                catch (Exception e)
                {
                    Debug.LogWarning("Ошибка восстановления сохранения: " + e.Message);
                    skipLoadOnce = true;
                    SceneManager.LoadScene(gameObject.scene.path);
                    yield break;
                }
                if (!next) yield break;
                yield return routine.Current;
            }
        }

        void Update()
        {
            if (!director || restoring || loading) return;
            if (director.PlayerFailed)
            {
                if (failedAt < 0) failedAt = Time.unscaledTime;
                if (!defeatMenuShown && Time.unscaledTime - failedAt >= .7f)
                    defeatMenuShown = PauseMenu.ShowDefeat(director.FailureReason);
                return;
            }
            failedAt = -1;
            defeatMenuShown = false;
            if (PauseMenu.IsPaused) return;
            int stage = director.CurrentMissionNumber;
            var power = director.GetComponent<ShipPowerMission>();
            if (power && power.FinalSystemsChecked) stage = 13;
            if (director.InControl && stage > savedStage && !busy && Time.time >= retryAt)
                StartCoroutine(WriteCheckpoint(stage));
        }

        internal static void RestartFromBeginning(int buildIndex)
        {
            skipLoadOnce = true;
            MissionIntroSequence.Begin(buildIndex);
        }
        internal static void CancelPendingFreshStart() => skipLoadOnce = false;

        public void Recover()
        {
            if (loading || restoring || busy) return;
            loading = true;
            SceneManager.LoadScene(gameObject.scene.path);
        }

        internal IEnumerator SaveBeforeDeparture()
        {
            while (busy) yield return null;
            yield return WriteCheckpoint(13);
        }

        IEnumerator WriteCheckpoint(int stage)
        {
            busy = true;
            var hud = FindAnyObjectByType<MissionHud>();
            if (hud) hud.ShowSaving();
            yield return null; // Let all interactions in the completion frame finish first.
            try
            {
                string json = JsonUtility.ToJson(Capture(stage));
                string temporary = SavePath + ".tmp";
                Directory.CreateDirectory(Path.GetDirectoryName(SavePath));
                File.WriteAllText(temporary, json);
                if (File.Exists(SavePath)) File.Replace(temporary, SavePath, SavePath + ".bak");
                else File.Move(temporary, SavePath);
                savedStage = stage;
            }
            catch (Exception e)
            {
                retryAt = Time.time + 5;
                if (hud) hud.ShowSaveError();
                Debug.LogWarning("Не удалось сохранить задание: " + e.Message);
            }
            busy = false;
        }

        internal Save Capture(int stage)
        {
            var economy = director.GetComponent<LunarEconomy>();
            var inventory = director.player.GetComponent<RightHandInventory>();
            var power = director.GetComponent<ShipPowerMission>();
            var filter = director.airFilterMission;
            var rover = FindAnyObjectByType<LunarCargoRover>();
            var placement = director.player.GetComponent<SupplyPlacement>();
            var structures = Array.FindAll(FindObjectsByType<PlacedSupply>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID),
                structure => structure.gameObject.activeInHierarchy || placement && placement.IncludesMoving(structure.transform));
            var devices = new List<PowerDevice> { power.installedPanel.GetComponent<PowerDevice>() };
            var s = new Save {
                scene = gameObject.scene.path, nextMission = stage, flags = director.CaptureMissionFlags(),
                ore = economy.RawIron, ingots = economy.Ingots, totalIngots = economy.TotalIngotsCollected,
                filterCarrying = filter.Carrying, filterInstalled = filter.Installed, filter = new Pose(filter.recoveryFilter.transform),
                panelCarrying = power.Carrying, panelInstalled = power.PanelInstalled, fueled = power.MethaneFueled,
                finalCheck = power.FinalSystemsChecked, panel = new Pose(power.installedPanel.transform), loosePanel = new Pose(power.loosePanel.transform),
                rover = rover ? new Pose(rover.transform) : null, undelivered = economy.UndeliveredOrder,
                repairs = new bool[5], structures = new Structure[structures.Length]
            };
            if (LunarDayNight.Instance) s.daylightPhase = LunarDayNight.Instance.phase;
            for (int i = 0; i < 5; i++) s.repairs[i] = director.crashStates.IsRepaired(i);
            for (int i = 0; i < structures.Length; i++)
            {
                var obj = structures[i]; var device = obj.GetComponent<PowerDevice>();
                devices.Add(device);
                s.structures[i] = new Structure { kind = obj.kind, pose = new Pose(obj.transform),
                    energy = device ? device.Energy : 0, remaining = obj.Remaining, boosted = obj.Boosted };
            }
            var items = new List<Item>();
            foreach (var obj in FindObjectsByType<CarryableItem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                int slot = -1, station = -1, dock = -1;
                for (int i = 0; i < 3; i++) if (inventory.SlotItem(i) == obj) slot = i;
                for (int i = 0; i < structures.Length; i++)
                    if (structures[i].TryGetComponent<ChargingStation>(out var charger))
                        for (int j = 0; j < 2; j++) if (charger.BatteryAt(j) == obj) { station = i; dock = j; }
                if (!obj.gameObject.activeInHierarchy && slot < 0 && station < 0) continue;
                items.Add(new Item { kind = obj.supplyItem, material = obj.material, name = obj.name,
                    charge = obj.charge, pose = new Pose(obj.transform), slot = slot, station = station, dock = dock,
                    drillBattery = obj.supplyItem == SupplyItemId.Drill && obj.model && obj.model.transform.Find("Installed drill battery") });
            }
            s.items = items.ToArray();
            var wires = new List<Wire>();
            var network = director.GetComponent<LunarPowerNetwork>();
            foreach (var wire in network.Cables)
                if (wire && devices.Contains(wire.Output.device) && devices.Contains(wire.Input.device))
                    wires.Add(new Wire { from = devices.IndexOf(wire.Output.device), to = devices.IndexOf(wire.Input.device),
                        output = Array.IndexOf(wire.Output.device.GetComponentsInChildren<PowerPort>(true), wire.Output),
                        input = Array.IndexOf(wire.Input.device.GetComponentsInChildren<PowerPort>(true), wire.Input) });
            s.wires = wires.ToArray();
            var ore = new List<Rock>();
            foreach (var rock in FindObjectsByType<LunarRock>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (rock.MiningHits > 0) ore.Add(new Rock { path = Identity(rock.transform), hits = rock.MiningHits });
            s.oreRocks = ore.ToArray();
            var cave = new List<Rock>();
            foreach (var rock in FindObjectsByType<CaveRubbleRock>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (rock.Cuts > 0) cave.Add(new Rock { path = Identity(rock.transform), hits = rock.Cuts });
            s.caveRocks = cave.ToArray();
            return s;
        }

        IEnumerator Restore(Save s)
        {
            // Director/inventory Start methods must finish before applying a checkpoint.
            yield return null;
            var economy = director.GetComponent<LunarEconomy>();
            var inventory = director.player.GetComponent<RightHandInventory>();
            var placement = director.player.GetComponent<SupplyPlacement>();
            var power = director.GetComponent<ShipPowerMission>();
            director.ResumeCheckpoint(s.flags);
            if (LunarDayNight.Instance) { LunarDayNight.Instance.phase = s.daylightPhase; LunarDayNight.Instance.Evaluate(); }
            director.airFilterMission.RestoreCheckpoint(s.filterCarrying, s.filterInstalled, s.filter.position, s.filter.rotation);
            power.RestoreCheckpoint(s.panelCarrying, s.panelInstalled, s.fueled, s.finalCheck, s.panel.position, s.panel.rotation,
                s.loosePanel.position, s.loosePanel.rotation);
            for (int i = 0; i < Mathf.Min(5, s.repairs.Length); i++) if (s.repairs[i]) director.crashStates.Repair(i);
            economy.RestoreBalances(s.ore, s.ingots, s.totalIngots);
            var originalItems = FindObjectsByType<CarryableItem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            inventory.ClearCheckpointSlots();
            foreach (var item in originalItems) item.gameObject.SetActive(false);
            var structures = new List<PlacedSupply>();
            var devices = new List<PowerDevice> { power.installedPanel.GetComponent<PowerDevice>() };
            foreach (var record in s.structures)
            {
                var product = economy.Catalog.Find(record.kind);
                var structure = placement.RestoreStructure(product, record.pose.position, record.pose.rotation);
                structure.RestoreProcessing(record.remaining, record.boosted);
                var device = structure.GetComponent<PowerDevice>();
                if (device) device.RestoreEnergy(record.energy);
                structures.Add(structure); devices.Add(device);
            }
            foreach (var record in s.items)
            {
                CarryableItem obj = null;
                if (record.kind == SupplyItemId.None && record.material == IronMaterial.None)
                    obj = Array.Find(originalItems, item => item && item.name == record.name);
                else
                {
                    var prefab = record.material == IronMaterial.Ore ? economy.Catalog.orePrefab :
                        record.material == IronMaterial.Ingot ? economy.Catalog.ingotPrefab : economy.Catalog.Find(record.kind)?.itemPrefab;
                    if (prefab) obj = economy.SpawnItem(prefab, record.pose.position, Vector3.zero);
                }
                if (!obj) continue;
                obj.Drop(record.pose.position); obj.transform.rotation = record.pose.rotation; obj.SetCharge(record.charge);
                if (record.drillBattery) economy.AttachDrillBatteryVisual(obj, economy.Catalog.Find(SupplyItemId.Battery).itemPrefab.model);
                if (record.slot >= 0) inventory.RestoreCheckpointSlot(record.slot, obj);
                else if (record.station >= 0 && record.station < structures.Count && record.dock >= 0 && record.dock < 2 &&
                    structures[record.station].TryGetComponent<ChargingStation>(out var charger)) charger.RestoreBattery(record.dock, obj);
            }
            if (s.undelivered != SupplyItemId.None)
            {
                var product = economy.Catalog.Find(s.undelivered);
                if (product != null) economy.SpawnItem(product.itemPrefab, director.exitPoint.position + Vector3.up * .8f, Vector3.zero);
            }
            foreach (var rock in FindObjectsByType<LunarRock>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                foreach (var record in s.oreRocks ?? Array.Empty<Rock>()) if (record.path == Identity(rock.transform)) rock.RestoreMining(record.hits);
            foreach (var rock in FindObjectsByType<CaveRubbleRock>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                foreach (var record in s.caveRocks ?? Array.Empty<Rock>()) if (record.path == Identity(rock.transform)) rock.RestoreCuts(record.hits);
            var rover = FindAnyObjectByType<LunarCargoRover>();
            if (rover && s.rover != null)
            {
                rover.transform.SetPositionAndRotation(s.rover.position, s.rover.rotation);
                if (rover.TryGetComponent<Rigidbody>(out var body)) { body.position = s.rover.position; body.rotation = s.rover.rotation; }
            }
            yield return null; // The panel's mast/socket and equipment must be initialized before wiring.
            var network = director.GetComponent<LunarPowerNetwork>();
            foreach (var wire in s.wires ?? Array.Empty<Wire>())
            {
                if (wire.from < 0 || wire.to < 0 || wire.from >= devices.Count || wire.to >= devices.Count || !devices[wire.from] || !devices[wire.to]) continue;
                var outputs = devices[wire.from].GetComponentsInChildren<PowerPort>(true);
                var inputs = devices[wire.to].GetComponentsInChildren<PowerPort>(true);
                if (wire.output >= 0 && wire.input >= 0 && wire.output < outputs.Length && wire.input < inputs.Length)
                    if (!network.RestoreConnection(outputs[wire.output], inputs[wire.input]))
                        Debug.LogWarning("Не удалось восстановить подключение оборудования");
            }
            savedStage = s.nextMission;
            restoring = false;
            economy.Notify("ПРОГРЕСС ВОССТАНОВЛЕН · ВЫ В КОРАБЛЕ");
        }

        static string Identity(Transform t) => t.parent ? Identity(t.parent) + "/" + t.GetSiblingIndex() : t.GetSiblingIndex().ToString();
    }
}
