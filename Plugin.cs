using DieselExileTools.Common;
using DieselExileTools.Common.Structs;
using DieselExileTools.ExileCore2;
using ExileCore2;
using ExileCore2.PoEMemory.Components;
using ExileCore2.PoEMemory.MemoryObjects;
using ExileCore2.Shared.Cache;
using ExileCore2.Shared.Enums;
using ExileCore2.Shared.Helpers;
using ImGuiNET;
using System.Text.RegularExpressions;
using System.Threading.Channels;
using Vortice.Direct3D11;
using static DieselExileTools.DXT;
using static ItemFilterLibrary.ItemData;
using EC2_RectangleF = ExileCore2.Shared.RectangleF;
using SColor = System.Drawing.Color;
using SVector2 = System.Numerics.Vector2;


namespace MapInfo;

public class Plugin : BaseSettingsPlugin<Settings> {
    private readonly TimeCache<List<MapData>> _inventory_MapData;
    private readonly TimeCache<List<MapData>> _stashTab_MapData;
    private readonly TimeCache<List<MapData>> _otherShop_MapData;
    private readonly TimeCache<List<MapData>> _myShop_MapData;
    private bool IsStashVisible {
        get {
            var ui = GameController?.IngameState?.IngameUi;
            return ui?.StashElement?.IsVisible == true || ui?.GuildStashElement?.IsVisible == true;
        }
    }
    private bool IsInventoryVisible => GameController?.IngameState?.IngameUi?.InventoryPanel?.IsVisible == true;
    private bool IsMyShopVisible => GameController?.IngameState?.IngameUi?.OfflineMerchantPanel?.IsVisible == true;
    private bool IsOtherShopVisible => GameController?.IngameState?.IngameUi?.PurchaseWindowHideout?.IsVisible == true;

    private List<MapData> GetInventoryMaps() {
        var inventoryItems = new List<MapData>();

        if (!IsInventoryVisible) return inventoryItems;

        var inventory = GameController?.Game?.IngameState?.Data?.ServerData?.PlayerInventories?[0]?.Inventory;
        var items = inventory?.InventorySlotItems;

        if (items == null) return inventoryItems;

        foreach (var item in items) {
            if (item?.Item == null || item.Address == 0) continue;

            var itemEntity = item.Item;
            if (itemEntity == null || !itemEntity.HasComponent<Map>() || !itemEntity.HasComponent<Mods>()) continue;

            var mapData = new MapData(itemEntity, item.GetClientRect());

            inventoryItems.Add(mapData);
        }

        return inventoryItems;
    }
    private List<MapData> GetStashItems() {
        var stashItems = new List<MapData>();

        if (!IsStashVisible) return stashItems;
        var ingameUi = GameController?.Game?.IngameState?.IngameUi;
        if (ingameUi == null) return stashItems;

        var visibleStash = default(Inventory);
        try {
            if (ingameUi.StashElement?.IsVisible == true) {
                visibleStash = ingameUi.StashElement.VisibleStash;
            }
            else if (ingameUi.GuildStashElement?.IsVisible == true) {
                visibleStash = ingameUi.GuildStashElement.VisibleStash;
            }
        }
        catch {
            return stashItems;
        }
        if (visibleStash == null) return stashItems;


        foreach (var item in visibleStash.VisibleInventoryItems) {
            if (item?.Item == null || item.Address == 0) continue;

            var itemEntity = item.Item;
            if (itemEntity == null || !itemEntity.HasComponent<Map>() || !itemEntity.HasComponent<Mods>()) continue;

            var mapData = new MapData(itemEntity, item.GetClientRect());

            stashItems.Add(mapData);
        }

        return stashItems;
    }
    private List<MapData> GetOtherShopItems() {
        var items = new List<MapData>();

        if (!IsOtherShopVisible) return items;
        var inventoryItems = GameController?.Game?.IngameState?.IngameUi?.PurchaseWindowHideout?.TabContainer?.VisibleStash?.VisibleInventoryItems;
        if (inventoryItems == null || inventoryItems.Count < 1) return items;

        foreach (var item in inventoryItems) {
            if (item?.Item == null || item.Address == 0) continue;

            var itemEntity = item.Item;
            if (itemEntity == null || !itemEntity.HasComponent<Map>() || !itemEntity.HasComponent<Mods>()) continue;

            var mapData = new MapData(itemEntity, item.GetClientRect());

            items.Add(mapData);
        }

        return items;
    }
    private List<MapData> GetMyShopItems() {
        var items = new List<MapData>();

        if (!IsMyShopVisible) return items;
        var inventoryItems = GameController?.Game?.IngameState?.IngameUi?.OfflineMerchantPanel?.VisibleStash?.VisibleInventoryItems;
        if (inventoryItems == null || inventoryItems.Count < 1) return items;

        foreach (var item in inventoryItems) {
            if (item?.Item == null || item.Address == 0) continue;

            var itemEntity = item.Item;
            if (itemEntity == null || !itemEntity.HasComponent<Map>() || !itemEntity.HasComponent<Mods>()) continue;

            var mapData = new MapData(itemEntity, item.GetClientRect());

            items.Add(mapData);
        }

        return items;
    }
    private bool IntersectsTooltip(EC2_RectangleF mapRect) {
        var hover = GameController?.IngameState?.UIHover;
        if (hover == null || hover.Address == 0) return false;
        if (hover.Tooltip == null) return false;
        if (hover.Tooltip.GetClientRectCache.Intersects(mapRect)) return true;

        return false;
    }
    private bool MapFilterMatch(MapData mapData) {
        var activePresetSettings = Settings.ActivePreset;

        var filters = new List<(bool Enabled, int MapValue, int Threshold, float Weight)> {
            (activePresetSettings.ItemRarity, mapData.ItemRarityPCT, activePresetSettings.ItemRarity_Value, activePresetSettings.ItemRarity_Weight),
            (activePresetSettings.PackSize, mapData.PackSizePCT, activePresetSettings.PackSize_Value, activePresetSettings.PackSize_Weight),
            (activePresetSettings.MonsterRarity, mapData.MonsterRarityPCT, activePresetSettings.MonsterRarity_Value, activePresetSettings.MonsterRarity_Weight),
            (activePresetSettings.MonsterEffectiveness, mapData.MonsterEffectivenessPCT, activePresetSettings.MonsterEffectiveness_Value, activePresetSettings.MonsterEffectiveness_Weight),
            (activePresetSettings.WaystoneDropChance, mapData.WaystoneDropChancePCT, activePresetSettings.WaystoneDropChance_Value, activePresetSettings.WaystoneDropChance_Weight)
        };

        if(activePresetSettings.Tier && mapData.Tier <= activePresetSettings.Tier_Value) return false;

        if (!filters.Any(f => f.Enabled)) return false;

        float totalWeightedScore = 0f;
        int passedCount = 0;
        bool allEnabledPass = true;

        foreach (var filter in filters) {
            if (filter.Enabled) {
                totalWeightedScore += (filter.MapValue * filter.Weight);
                if (filter.MapValue < filter.Threshold) {
                    allEnabledPass = false;
                }
                else {
                    passedCount++;
                }
            }
        }

        if (activePresetSettings.Count) return passedCount >= activePresetSettings.Count_Value;
        if (activePresetSettings.Weight) return totalWeightedScore >= activePresetSettings.Weight_Value;

        return allEnabledPass;
    }

    //--| Constructor |~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~
    public Plugin() {
        _inventory_MapData = new TimeCache<List<MapData>>(GetInventoryMaps, 500);
        _stashTab_MapData = new TimeCache<List<MapData>>(GetStashItems, 500);
        _otherShop_MapData = new TimeCache<List<MapData>>(GetOtherShopItems, 500);
        _myShop_MapData = new TimeCache<List<MapData>>(GetMyShopItems, 500);

    }
    //--| Initialise |~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~
    public override bool Initialise() {
        CanUseMultiThreading = true;
        Initialise_DXT();


        return base.Initialise();
    }
    private void Initialise_DXT() {
        //DBug.AdditionalTools.Add(new DXT.FloatingToolbar.Button {
        //    Label = "BGLog",
        //    Tooltip = DXT.Tooltip.BasicOptions("Toggle Background Action Logging"),
        //    SetChecked = (bool state) => { Settings.LogInBackground = state; },
        //    GetChecked = () => Settings.LogInBackground,
        //});

        DXT.Initialise(new DXT.Config
        {
            PluginName = Name,
            PluginDirectory = DirectoryFullName,
            GameController = GameController,
            Graphics = Graphics,
            Settings = Settings.DXT,
        });
        DBug.LogHeader = (width, height) => {
            //DXT.Button.Draw($"{Name}Friendly", ref Settings.DebugFriendlyIcon, new DXT.Button.Options { Label = "Friendly", Width = 80, Height = 22 }); ImGui.SameLine();
        };
    }
    //--| Draw Settings |~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~
    public override void DrawSettings() {
        DXT.Button.Draw("ShowDBug", ref Settings.DXT.DBug.ShowToolbar, new DXT.Button.Options { Label = "DBug", Width = 100, Height = 22 });

        ImGui.Separator();

        DXT.Checkbox.Draw($"Enable Map Quick Filter", ref Settings.MapQuickFilter);

        DXT.ColorSelect.Draw($"FilterMatch_Color", "Map Quick Filter Match Color", ref Settings.FilterMatch_Color);
        ImGui.SameLine();
        ImGui.Text($"Filter Match Color");

        DXT.Slider.Draw($"FilterMatch_Thickness", ref Settings.FilterMatch_Thickness, new DXT.Slider.Options { Width = 100, Min = 1, Max = 5 });
        ImGui.SameLine();
        ImGui.Text("Filter Match Border Thickness");

        DXT.Slider.Draw($"FilterMatch_Rounding", ref Settings.FilterMatch_Rounding, new DXT.Slider.Options { Width = 100, Min = 1, Max = 10 });
        ImGui.SameLine();
        ImGui.Text("Filter Match Border Rounding");

        ImGui.Separator();

        DXT.ColorSelect.Draw($"BG_Color", "BG Color", ref Settings.BG_Color);
        ImGui.SameLine();
        ImGui.Text($"Label Background Color");

        DXT.ColorSelect.Draw($"LabelText_Color", "Label Text Color", ref Settings.LabelText_Color);
        ImGui.SameLine();
        ImGui.Text($"Label Text Color");

        ImGui.Separator();

        DXT.ColorSelect.Draw($"Corrupt_Color", "Mod Count Color: if Corrupt", ref Settings.Corrupt_Color);
        ImGui.SameLine();
        ImGui.Text($"Mod Count Color: if Corrupt");

        DXT.ColorSelect.Draw($"Magic_Color", "Mod Count Color: if Magic", ref Settings.Magic_Color);
        ImGui.SameLine();
        ImGui.Text($"Mod Count Color: if Magic");

        DXT.ColorSelect.Draw($"Rare_Color", "Mod Count Color: if Rare and empty affixes", ref Settings.Rare_Color);
        ImGui.SameLine();
        ImGui.Text($"Mod Count Color: if Rare and empty affixes");

        DXT.ColorSelect.Draw($"RareMaxMods_Color", "Mod Count Color: if Rare and max affixes", ref Settings.RareMaxMods_Color);
        ImGui.SameLine();
        ImGui.Text($"Mod Count Color: if Rare and max affixes");

        ImGui.Separator();

        DXT.ColorSelect.Draw($"ValueText_Color", "Value Text Color", ref Settings.ValueText_Color);
        ImGui.SameLine();
        ImGui.Text($"Default Value Text Color");

        DXT.ColorSelect.Draw($"ValueGoodText_Color", "Good Value Text Color", ref Settings.ValueGoodText_Color);
        ImGui.SameLine();
        ImGui.Text($"Good Value Text Color");

        DXT.ColorSelect.Draw($"ValueVeryGoodText_Color", "Very Good Value Text Color", ref Settings.ValueVeryGoodText_Color);
        ImGui.SameLine();
        ImGui.Text($"Very Good Value Text Color");

        ImGui.Separator();

        DrawMapTextOption("Packsize", ref Settings.PackSizePCT, ref Settings.GoodPackSizePCT, ref Settings.VeryGoodPackSizePCT);
        DrawMapTextOption("Item Rarity", ref Settings.ItemRarityPCT, ref Settings.GoodItemRarityPCT, ref Settings.VeryGoodItemRarityPCT);
        DrawMapTextOption("Monster Rarity", ref Settings.MonsterRarityPCT, ref Settings.GoodMonsterRarityPCT, ref Settings.VeryGoodMonsterRarityPCT);
        DrawMapTextOption("Monster Effectiveness", ref Settings.MonsterEffectivenessPCT, ref Settings.GoodMonsterEffectivenessPCT, ref Settings.VeryGoodMonsterEffectivenessPCT);
        DrawMapTextOption("Waystone Drop Chance", ref Settings.WaystoneDropChancePCT, ref Settings.GoodWaystoneDropChancePCT, ref Settings.VeryGoodWaystoneDropChancePCT);
    }
    
    private void DrawMapTextOption(string label, ref bool enable, ref int goodPCT, ref int veryGoodPCT) {
        DXT.Checkbox.Draw($"##Enable_{label}", $"Enable {label} Text", ref enable);
        ImGui.SameLine();
        DXT.Slider.Draw($"{label}GoodSlider", ref goodPCT, new DXT.Slider.Options { Width = 100, Min = 10, Max = 200 });
        ImGui.SameLine();
        ImGui.Text("Good");
        ImGui.SameLine();
        DXT.Slider.Draw($"{label}VeryGoodSlider", ref veryGoodPCT, new DXT.Slider.Options { Width = 100, Min = 10, Max = 200 });
        ImGui.SameLine();
        ImGui.Text($"Very Good | {label}");
    }
    //--| Tick |~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~
    public override void Tick() { }
    //--| Render |~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~
    public override void Render() {
        DBug.Render();

        var drawMapFilter = false;

        if (IsInventoryVisible) {
            drawMapFilter = true;
            foreach (var mapData in _inventory_MapData.Value) {
                RenderMap(mapData);
            }
        }
        if (IsStashVisible) {
            drawMapFilter = true;
            foreach (var mapData in _stashTab_MapData.Value) {
                RenderMap(mapData);
            }
        }
        if (IsOtherShopVisible) {
            drawMapFilter = true;
            foreach (var mapData in _otherShop_MapData.Value) {
                RenderMap(mapData);
            }
        }
        if (IsMyShopVisible) {
            drawMapFilter = true;
            foreach (var mapData in _myShop_MapData.Value) {
                RenderMap(mapData);
            }
        }
        if (Settings.MapQuickFilter && drawMapFilter) RenderMapFilterWindow();
    }

    private SColor GetValueColor(int value, int goodThreshold, int veryGoodThreshold) {
        if (value >= veryGoodThreshold) return Settings.ValueVeryGoodText_Color;
        if (value >= goodThreshold) return Settings.ValueGoodText_Color;
        return Settings.ValueText_Color;
    }
    public void RenderMap(MapData mapData) {
        if (IntersectsTooltip(mapData.ClientRectangle)) return;

        int startX = (int)mapData.ClientRectangle.Left + 2;
        int startY = (int)mapData.ClientRectangle.Top - 1;
        var textHeight = Graphics.MeasureText("X").Y - 3;
        var coloredTextOptions = new ColoredTextOptions { Padding = new DXTPadding(0, -3, 0, 0), BgColor = Settings.BG_Color };

        var implicitCountColor = Settings.LabelText_Color;
        if (mapData.IsCorrupted) implicitCountColor = Settings.Corrupt_Color;
        else if (mapData.Rarity == ItemRarity.Magic) implicitCountColor = Settings.Magic_Color;
        else if (mapData.Rarity == ItemRarity.Rare) implicitCountColor = mapData.NumImplicits >= 6 ? Settings.RareMaxMods_Color : Settings.Rare_Color;

        // Mod count
        var modCount_ColoredText = new ColoredText(Graphics, $"{mapData.NumPrefix + mapData.NumSuffix}", implicitCountColor );
        modCount_ColoredText.Draw(new SVector2(mapData.ClientRectangle.Right - modCount_ColoredText.Width - 4, startY), coloredTextOptions);

        var lineCount = 0;
        // Packsize   
        if (Settings.PackSizePCT) {
            var packsize_ColoredText = new ColoredText(Graphics, new List<ColorSegment> {
                new("PS", Settings.LabelText_Color),
                new($"{mapData.PackSizePCT}", GetValueColor(mapData.PackSizePCT, Settings.GoodItemRarityPCT, Settings.VeryGoodItemRarityPCT)),
            });
            packsize_ColoredText.Draw(new SVector2(startX, startY + (textHeight * lineCount)), coloredTextOptions);
            lineCount += 1;
        }
        // Item Rarity
        if (Settings.ItemRarityPCT) {
            var itemRarity_ColoredText = new ColoredText(Graphics, new List<ColorSegment> {
                new("IR", Settings.LabelText_Color),
                new($"{mapData.ItemRarityPCT}", GetValueColor(mapData.ItemRarityPCT, Settings.GoodItemRarityPCT, Settings.VeryGoodItemRarityPCT)),
            });
            itemRarity_ColoredText.Draw(new SVector2(startX, startY + (textHeight * lineCount)), coloredTextOptions);
            lineCount += 1;
        }
        // Monster Rarity
        if (Settings.MonsterRarityPCT) {
            var monsterRarity_ColoredText = new ColoredText(Graphics, new List<ColorSegment> {
                new("MR", Settings.LabelText_Color),
                new($"{mapData.MonsterRarityPCT}",GetValueColor(mapData.MonsterRarityPCT, Settings.GoodMonsterRarityPCT, Settings.VeryGoodMonsterRarityPCT) ),
            });
            monsterRarity_ColoredText.Draw(new SVector2(startX, startY + (textHeight * lineCount)), coloredTextOptions);
            lineCount += 1;
        }
        // Monster Effectiveness
        if (Settings.MonsterEffectivenessPCT) {
            var monsterEffectiveness_ColoredText = new ColoredText(Graphics, new List<ColorSegment> {
                new("ME", Settings.LabelText_Color),
                new($"{mapData.MonsterEffectivenessPCT}", GetValueColor(mapData.MonsterEffectivenessPCT, Settings.GoodMonsterEffectivenessPCT, Settings.VeryGoodMonsterEffectivenessPCT)),
            });
            monsterEffectiveness_ColoredText.Draw(new SVector2(startX, startY + (textHeight * lineCount)), coloredTextOptions);
            lineCount += 1;
        }
        // Waystone Drop Chance
        if (Settings.WaystoneDropChancePCT) {
            var waystoneDropChance_ColoredText = new ColoredText(Graphics, new List<ColorSegment> {
                new("WC", Settings.LabelText_Color),
                new($"{mapData.WaystoneDropChancePCT}", GetValueColor(mapData.WaystoneDropChancePCT, Settings.GoodWaystoneDropChancePCT, Settings.VeryGoodWaystoneDropChancePCT)),
            });
            waystoneDropChance_ColoredText.Draw(new SVector2(startX, startY + (textHeight * lineCount)), coloredTextOptions);
        }
        // Filter
        if (Settings.MapQuickFilter && MapFilterMatch(mapData)) {
            Graphics.DrawFrame(mapData.ClientRectangle, Settings.FilterMatch_Color, Settings.FilterMatch_Rounding, Settings.FilterMatch_Thickness, 0);
        }
    }

    private bool DrawWeightedFilterOption(string name, ref bool enable, ref float value, string? tooltip = null) {
        bool changed = DXT.Checkbox.Draw($"##{name}Checkbox", $"Enable {name}", ref enable);
        ImGui.SameLine();
        if (DXT.Slider.Draw($"##{name}WeightSlider", ref value, new DXT.Slider.Options { Max = 10, Step = .1f, Width = 100, Format = "%.1f", Tooltip = DXT.Tooltip.BasicOptions($"{name} weight") }))
            value = (float)Math.Round(value * 10f) / 10f;
        ImGui.SameLine();
        ImGui.TextColored(DXTC.Colors.Text.ToImguiVec4(), name);
        return changed;
    }
    private bool DrawFilterOption(string name, ref bool enable, ref int value, int sliderMax, int step, string format, string tooltip) {
        bool changed = DXT.Checkbox.Draw($"##{name}Checkbox", $"Enable {name}", ref enable);
        ImGui.SameLine();
        DXT.Slider.Draw($"##{name}Slider", ref value, new DXT.Slider.Options { Max=sliderMax, Step=step, Format=format, Width=100, Tooltip=DXT.Tooltip.BasicOptions(tooltip) });
        ImGui.SameLine();
        ImGui.TextColored(DXTC.Colors.Text.ToImguiVec4(), name);
        return changed;
    }
    private bool DrawFilterOption(string name, ref bool check, ref int value, int sliderMax, string tooltip) => DrawFilterOption(name, ref check, ref value, sliderMax, 1, null, tooltip);
    private bool DrawFilterOption(string name, ref bool check, ref int value) => DrawFilterOption(name, ref check, ref value, 200, 1, null, name);

    private string _renameBuffer = "";
    public void PresetRenamePopup() {
        DXTPadding padding = new(10, 10, 10, 10);
        if (DXT.PopupWindow.Begin("Rename Preset", new DXT.PopupWindow.Options { Title="Rename Preset",  Size = new SVector2(padding.Left + 200 + padding.Right, 80) })) {
            ImGui.Indent(padding.Left + 1);
            ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new SVector2(4, 4));

            ImGui.Dummy(new(0, padding.Top));

            DXT.Input.Draw("##renamePresetInput", ref _renameBuffer, new DXT.Input.Options { Width = 200 });

            if (DXT.Button.Draw("##renamePresetOK", new DXT.Button.Options { Label = "OK", Width = 98 })) {
                if (!string.IsNullOrWhiteSpace(_renameBuffer) &&
                    !Settings.Presets.Any(p => p.Name == _renameBuffer)) {
                    Settings.ActivePreset.Name = _renameBuffer;
                    Settings.ActivePresetName = _renameBuffer;
                    ImGui.CloseCurrentPopup();
                }
            }
            ImGui.SameLine();
            if (DXT.Button.Draw("##renamePresetOK", new DXT.Button.Options { Label = "Cancel", Width = 98 })) {
                ImGui.CloseCurrentPopup();
            }

            ImGui.PopStyleVar();
            ImGui.Unindent(padding.Left + 1);
            DXT.PopupWindow.End();
        }
    }
    private float _filterWindowHeight = 100;
    public void RenderMapFilterWindow() {
        if (DXT.Window.Begin("MapQuickFilter", ref Settings.MapQuickFilter, new DXT.Window.Options { Title = "Map Filter", LockWidth = 311, LockHeight = _filterWindowHeight })) {
            var startingPos = ImGui.GetCursorScreenPos();
            ImGui.Indent(3);

            if (DXT.Panel.Begin("MapFilterContents", new DXT.Panel.Options { Width = -3})) {
                ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new SVector2(3, 3));

                if (!Settings.Presets.Any(p => p.Name == Settings.ActivePresetName)) Settings.ActivePresetName = Settings.Presets[0].Name;
                int currentIndex = Settings.Presets.FindIndex(p => p.Name == Settings.ActivePresetName);

                if (DXT.Select.Draw("SelectedPreset", ref currentIndex, new DXT.Select.Options { Width = 170, Items = Settings.Presets.Select(p => p.Name).ToList() })) {
                    Settings.ActivePresetName = Settings.Presets[currentIndex].Name;
                }
                ImGui.SameLine();
                if (DXT.Button.Draw("New", new DXT.Button.Options { Label = "New", Width = 40, Tooltip = DXT.Tooltip.BasicOptions("Add a new preset") })) {
                    var newPreset = new MapFilterSettings("New Preset");
                    Settings.Presets.Add(newPreset);
                    Settings.ActivePresetName = "New Preset";
                }
                ImGui.SameLine();
                if (DXT.Button.Draw("Rename", new DXT.Button.Options { Label = "Ren", Width = 40, Tooltip = DXT.Tooltip.BasicOptions("Rename the selected preset") })) {
                    _renameBuffer = Settings.ActivePreset.Name;
                    DXT.PopupWindow.Open("Rename Preset");
                    //ImGui.OpenPopup("Rename Preset");
                }
                ImGui.SameLine();
                if (DXT.Button.Draw("Delete", new DXT.Button.Options { Label = "Del", Width = 40, Tooltip = DXT.Tooltip.BasicOptions("Delete the selected preset") })) {
                    if (Settings.Presets.Count > 1) {
                        Settings.Presets.RemoveAt(currentIndex);
                        Settings.ActivePresetName = Settings.Presets[0].Name;
                    }
                }
                PresetRenamePopup();

                var activePresetSettings = Settings.ActivePreset;

                DrawFilterOption("Map Tier", ref activePresetSettings.Tier, ref activePresetSettings.Tier_Value, 16, 1, ">%d", "Filter by map tier");

                ImGui.Separator();

                if (DrawFilterOption("Count", ref activePresetSettings.Count, ref activePresetSettings.Count_Value, 5, "Filter by count of enabled filters"))
                    if (activePresetSettings.Count) activePresetSettings.Weight = false;
                if (DrawFilterOption("Weight", ref activePresetSettings.Weight, ref activePresetSettings.Weight_Value, 1000, 1, null, "Filter by weight of enabled filters"))
                    if (activePresetSettings.Weight) activePresetSettings.Count = false;
                
                ImGui.Separator();
                
                if (activePresetSettings.Weight) {
                    DrawWeightedFilterOption("Pack Size", ref activePresetSettings.PackSize, ref activePresetSettings.PackSize_Weight);
                    DrawWeightedFilterOption("Item Rarity", ref activePresetSettings.ItemRarity, ref activePresetSettings.ItemRarity_Weight);
                    DrawWeightedFilterOption("Monster Rarity", ref activePresetSettings.MonsterRarity, ref activePresetSettings.MonsterRarity_Weight);
                    DrawWeightedFilterOption("Monster Effectiveness", ref activePresetSettings.MonsterEffectiveness, ref activePresetSettings.MonsterEffectiveness_Weight);
                    DrawWeightedFilterOption("Waystone Drop Chance", ref activePresetSettings.WaystoneDropChance, ref activePresetSettings.WaystoneDropChance_Weight);
                }
                else {
                    DrawFilterOption("Pack Size", ref activePresetSettings.PackSize, ref activePresetSettings.PackSize_Value);
                    DrawFilterOption("Item Rarity", ref activePresetSettings.ItemRarity, ref activePresetSettings.ItemRarity_Value);
                    DrawFilterOption("Monster Rarity", ref activePresetSettings.MonsterRarity, ref activePresetSettings.MonsterRarity_Value);
                    DrawFilterOption("Monster Effectiveness", ref activePresetSettings.MonsterEffectiveness, ref activePresetSettings.MonsterEffectiveness_Value);
                    DrawFilterOption("Waystone Drop Chance", ref activePresetSettings.WaystoneDropChance, ref activePresetSettings.WaystoneDropChance_Value);
                }

                ImGui.PopStyleVar();
                ImGui.Dummy(new SVector2(0, 0)); // Panel Bottom Padding
                DXT.Panel.End("MapFilterContents");
            }

            ImGui.Unindent(3);
            ImGui.Dummy(new SVector2(0, 3)); // Window Bottom Padding
            _filterWindowHeight = (ImGui.GetCursorScreenPos().Y - startingPos.Y) + 20;
            DXT.Window.End();
        }
    }

}
