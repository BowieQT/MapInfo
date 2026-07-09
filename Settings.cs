using DieselExileTools.Common;
using DieselExileTools.ExileCore2;
using ExileCore2.Shared.Interfaces;
using ExileCore2.Shared.Nodes;
using Newtonsoft.Json;
using SColor = System.Drawing.Color;

namespace MapInfo;

public class MapFilterSettings {
    public string Name;

    public bool Tier = false;
    public int Tier_Value = 0;

    public bool Count = false;
    public int Count_Value = 0;

    public bool Weight = false;
    public int Weight_Value = 0;

    public bool ItemRarity = false;
    public int ItemRarity_Value = 0;
    public float ItemRarity_Weight = 1;

    public bool PackSize = false;
    public int PackSize_Value = 0;
    public float PackSize_Weight = 1;

    public bool MonsterRarity = false;
    public int MonsterRarity_Value = 0;
    public float MonsterRarity_Weight = 1;

    public bool MonsterEffectiveness = false;
    public int MonsterEffectiveness_Value = 0;
    public float MonsterEffectiveness_Weight = 1;

    public bool WaystoneDropChance = false;
    public int WaystoneDropChance_Value = 0;
    public float WaystoneDropChance_Weight = 1;

    [JsonConstructor]
    public MapFilterSettings(string name) {
        Name = name;
    }

}

public sealed class Settings : ISettings {
    public ToggleNode Enable { get; set; } = new(true);

    public DXTSettings DXT { get; set; } = new();
    public bool Debug = false;

    public bool MapQuickFilter = true;
    public SColor FilterMatch_Color = SColor.FromArgb(118, 255, 3);
    public int FilterMatch_Thickness = 2;
    public int FilterMatch_Rounding = 4;

    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public List<MapFilterSettings> Presets { get; set; } = [ new MapFilterSettings("Default") ];
    public string ActivePresetName { get; set; } = "Default";
    [JsonIgnore]
    public MapFilterSettings ActivePreset => Presets.FirstOrDefault(p => p.Name == ActivePresetName) ?? Presets[0];

    public SColor BG_Color = SColor.FromArgb(200, 0, 0, 0);
    public SColor LabelText_Color = SColor.FromArgb(207, 216, 220);

    public SColor ValueText_Color = SColor.FromArgb(255, 61, 0);
    public SColor ValueGoodText_Color = SColor.FromArgb(255, 214, 0);
    public SColor ValueVeryGoodText_Color = SColor.FromArgb(118, 255, 3);

    public SColor Magic_Color = SColor.FromArgb(0, 145, 234);
    public SColor Rare_Color = SColor.FromArgb(255, 214, 0);
    public SColor RareMaxMods_Color = SColor.FromArgb(255, 111, 0);
    public SColor Corrupt_Color = SColor.FromArgb(221, 44, 0);

    public bool PackSizePCT = true;
    public bool ItemRarityPCT = true;
    public bool MonsterRarityPCT = true;
    public bool MonsterEffectivenessPCT = true;
    public bool WaystoneDropChancePCT = true;

    public int GoodPackSizePCT = 20;
    public int GoodItemRarityPCT = 20;
    public int GoodMonsterRarityPCT = 20;
    public int GoodMonsterEffectivenessPCT = 20;
    public int GoodWaystoneDropChancePCT = 100;

    public int VeryGoodPackSizePCT = 30;
    public int VeryGoodItemRarityPCT = 30;
    public int VeryGoodMonsterRarityPCT = 30;
    public int VeryGoodMonsterEffectivenessPCT = 30;
    public int VeryGoodWaystoneDropChancePCT = 150;



}
