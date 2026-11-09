using System;
using UnityEngine;

namespace MissionMoon
{
    public enum IronMaterial { None, Ore, Ingot }
    public enum SupplyItemId { None, Furnace, MethaneTank, OxygenTank, Drill, Battery, Platform, ChargingStation, Hammer, Medkit }

    [CreateAssetMenu(menuName = "Mission Moon/Supply catalog")]
    public sealed class SupplyCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Product
        {
            public SupplyItemId id;
            public string title, mark;
            [TextArea] public string description;
            [Min(1)] public int price = 1;
            public IronMaterial payment;
            public CarryableItem itemPrefab;
            public GameObject placedModel;
            public Vector3 footprint = Vector3.one;
            public bool Placeable => id == SupplyItemId.Furnace || id == SupplyItemId.Platform || id == SupplyItemId.ChargingStation;
        }

        public Product[] products = Array.Empty<Product>();
        public GameObject saucerPrefab;
        public AnimationClip saucerEffects;
        public Material warpMaterial;
        public CarryableItem orePrefab, ingotPrefab;
        public CarryableItem filledOxygen, filledMethane, chargedBattery;
        [Min(1)] public int orePerIngot = 2;
        [Min(.1f)] public float smeltSeconds = 5;
        [Min(6)] public float deliverySeconds = 30;
        [Min(4)] public float saucerHoverHeight = 12;
        public Product Find(SupplyItemId id) => Array.Find(products, p => p.id == id);
    }
}
