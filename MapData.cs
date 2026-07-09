using ExileCore2.PoEMemory.Components;
using ExileCore2.PoEMemory.MemoryObjects;
using ExileCore2.Shared.Enums;
using EC2_RectangleF = ExileCore2.Shared.RectangleF;


namespace MapInfo {
    public class MapData {
        private const string _packSizeKey = "map_pack_size_+%_final_from_map";
        private const string _itemRarityKey = "map_item_drop_rarity_+%_final_from_map";
        private const string _monsterRarityKey = "map_number_of_magic_and_rare_packs_+%_final_and_rare_monster_modifiers_chance_+%_final_from_map";
        private const string _monsterEffectivenessKey = "map_monster_potency_+%_final_from_map";
        private const string _waystoneDropChanceKey = "map_map_item_drop_chance_+%_final_from_map";
        public string Name { get; } = string.Empty;
        public Entity Entity { get; }

        public int ItemRarityPCT { get; } = 0;
        public int PackSizePCT { get; } = 0;
        public int MonsterRarityPCT { get; } = 0;
        public int MonsterEffectivenessPCT { get; } = 0;
        public int WaystoneDropChancePCT { get; } = 0;
        public int NumPrefix { get; } = 0;
        public int NumSuffix { get; } = 0;
        public int NumImplicits => NumPrefix + NumSuffix;
        public bool IsCorrupted { get; } = false;
        public int Tier { get; } = 0;
        public ItemRarity Rarity { get; } = ItemRarity.Normal;

        public EC2_RectangleF ClientRectangle { get; set; }

        public MapData(Entity entity, EC2_RectangleF clientRect) {
            Entity = entity;
            ClientRectangle = clientRect;
            Name = entity.GetComponent<Base>()?.Name ?? "Unknown";
            Tier = entity.GetComponent<Map>()?.Tier ?? 0;

            entity.TryGetComponent<Mods>(out var modsComp);

            if (modsComp == null) return;
            if (!modsComp.Identified) return;

            entity.TryGetComponent<Base>(out var baseComp);
            if (baseComp != null && baseComp.isCorrupted) IsCorrupted = true;

            Rarity = modsComp.ItemRarity;

            if (modsComp.ExplicitMods.Count > 0) {
                foreach (var mod in modsComp.ExplicitMods) {
                    if (mod.ModRecord.AffixType == ModType.Prefix) NumPrefix++;
                    if (mod.ModRecord.AffixType == ModType.Suffix) NumSuffix++;

                    for (int i = 0; i < mod.ModRecord.StatNames.Count(); i++) {
                        string currentKey = mod.ModRecord.StatNames[i].Key;
                        switch (currentKey) {
                            case _packSizeKey:
                                if (i < mod.Values.Count) PackSizePCT += mod.Values[i];
                                break;
                            case _monsterRarityKey:
                                if (i < mod.Values.Count) MonsterRarityPCT += mod.Values[i];
                                break;
                            case _itemRarityKey:
                                if (i < mod.Values.Count) ItemRarityPCT += mod.Values[i];
                                break;
                            case _monsterEffectivenessKey:
                                if (i < mod.Values.Count) MonsterEffectivenessPCT += mod.Values[i];
                                break;
                            case _waystoneDropChanceKey:
                                if (i < mod.Values.Count) WaystoneDropChancePCT += mod.Values[i];
                                break;
                            default:
                                break;
                        }
                    }
                }
            }

        }
    }

}
