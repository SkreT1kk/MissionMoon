using TMPro;
using UnityEngine;

namespace MissionMoon
{
    public sealed class PlacedSupply : MonoBehaviour
    {
        public SupplyItemId kind;
        public Vector3 footprint;
        LunarEconomy economy;
        TextMeshPro label;
        float remaining;
        bool boosted;
        PowerDevice power;
        public bool Processing => remaining > 0;
        internal float Remaining => remaining;
        internal bool Boosted => boosted;
        internal void RestoreProcessing(float seconds, bool methane) { remaining = Mathf.Max(0, seconds); boosted = methane; }
        public Vector3 Surface => transform.position + transform.up *
            (kind == SupplyItemId.Platform && GetComponent<BoxCollider>() ? GetComponent<BoxCollider>().size.y : footprint.y);

        internal void Initialize(SupplyCatalog.Product product, LunarEconomy owner)
        {
            kind = product.id;
            footprint = product.footprint;
            economy = owner;
            var text = new GameObject("Structure label", typeof(TextMeshPro));
            text.transform.SetParent(transform, false);
            text.transform.localPosition = new Vector3(0, footprint.y + .18f, 0);
            label = text.GetComponent<TextMeshPro>();
            label.font = owner.Typeface;
            label.fontSize = 2.4f;
            label.alignment = TextAlignmentOptions.Center;
            label.rectTransform.sizeDelta = new Vector2(2.5f, .5f);
            label.color = new Color32(255, 181, 105, 255);
            label.gameObject.SetActive(kind != SupplyItemId.ChargingStation);
            UpdateLabel();
        }

        public bool TrySmelt(out string message)
        {
            if (kind != SupplyItemId.Furnace)
            {
                message = "ПЛОЩАДКА · СТАВЬТЕ ОБЪЕКТЫ НА ПОВЕРХНОСТЬ";
                return false;
            }
            if (Processing) { message = "ПЛАВКА УЖЕ ИДЁТ"; return false; }
            power = GetComponent<PowerDevice>();
            if (!power || !power.Network || !power.Network.CanSupplyNow(power, power.furnaceRate))
            { message = "НЕТ ПИТАНИЯ · ПОДКЛЮЧИТЕ ПЕЧЬ К ПАНЕЛИ ИЛИ СТАНЦИИ"; return false; }
            if (!economy.Catalog.ingotPrefab || !economy.TrySpend(IronMaterial.Ore, economy.Catalog.orePerIngot))
            {
                message = $"НУЖНО {economy.Catalog.orePerIngot} РУДЫ";
                return false;
            }
            remaining = economy.Catalog.smeltSeconds;
            boosted = false;
            message = "ПЛАВКА НАЧАТА";
            UpdateLabel();
            return true;
        }

        internal bool AddMethane()
        {
            if (!Processing || boosted) return false;
            remaining *= .5f;
            boosted = true;
            return true;
        }

        void Update()
        {
            if (!power) power = GetComponent<PowerDevice>();
            if (remaining > 0 && power && power.Powered)
            {
                remaining = Mathf.Max(0, remaining - Time.deltaTime);
                if (remaining == 0)
                {
                    var position = Surface + transform.forward * (.4f + footprint.z * .5f) + Vector3.up * .15f;
                    economy.SpawnItem(economy.Catalog.ingotPrefab, position, Vector3.up * .2f);
                }
            }
            UpdateLabel();
            if (economy && economy.View)
                label.transform.rotation = economy.View.transform.rotation;
        }

        void UpdateLabel()
        {
            if (!label) return;
            label.text = kind == SupplyItemId.Platform ? "ПЛОЩАДКА" : kind == SupplyItemId.ChargingStation ? "ЗАРЯДНАЯ СТАНЦИЯ" :
                Processing ? power && power.Powered ? $"ПЕЧЬ · {Mathf.CeilToInt(remaining)} с" : "ПЕЧЬ · НЕТ ЭНЕРГИИ" : "ПЕЧЬ";
        }
    }
}
