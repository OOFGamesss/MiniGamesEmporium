using System;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using MiniGamesEmporium.Config;
using MiniGamesEmporium.Games.DeathrollTournament.Models;
using MiniGamesEmporium.UI.Components;

/// <summary>Renders the prize type selector (Gil pot / Item / Custom text) shared by the start door and settings tab.</summary>

namespace MiniGamesEmporium.Games.DeathrollTournament.UI.Components;
public static class DeathrollPrizeFields
{
    private const float QuantityFieldWidth = 120f;

    public static void Draw(PluginConfiguration config, string imguiSuffix, float fieldWidth)
    {
        var cfg = config.DeathrollTournament;
        ImGui.TextDisabled("Prize");
        ImGui.Spacing();
        if (cfg.HasSeparatePrizes())
        {
            ImGui.PushTextWrapPos(ImGui.GetContentRegionMax().X);
            ImGui.TextUnformatted("1st, 2nd and 3rd have their own prizes. Set them under 3rd Place below.");
            ImGui.PopTextWrapPos();
            return;
        }

        var prize   = cfg.GetPlacePrize(1);
        var changed = DrawTypePicker("Gil Pot", $"Main_{imguiSuffix}", false, ref prize);
        changed |= DrawItemOrCustomFields($"Main_{imguiSuffix}", fieldWidth, ref prize);
        if (!changed) return;
        cfg.SetPlacePrize(1, prize);
        config.Save();
    }

    public static bool DrawTypePicker(string gilLabel, string idSuffix, bool allowNone, ref DeathrollPlacePrize prize)
    {
        var changed = DrawTypeButton(gilLabel, DeathrollPrizeType.Gil, idSuffix, ref prize);
        ImGui.SameLine();
        changed |= DrawTypeButton("Item", DeathrollPrizeType.Item, idSuffix, ref prize);
        ImGui.SameLine();
        changed |= DrawTypeButton("Custom", DeathrollPrizeType.Custom, idSuffix, ref prize);
        if (!allowNone) return changed;
        ImGui.SameLine();
        changed |= DrawTypeButton("None", DeathrollPrizeType.None, idSuffix, ref prize);
        return changed;
    }

    public static bool DrawItemOrCustomFields(string idSuffix, float fieldWidth, ref DeathrollPlacePrize prize)
    {
        if (prize.Type == DeathrollPrizeType.Item) return DrawItemFields(idSuffix, fieldWidth, ref prize);
        if (prize.Type == DeathrollPrizeType.Custom) return DrawCustomTextField(idSuffix, fieldWidth, ref prize);
        return false;
    }

    private static bool DrawTypeButton(string label, DeathrollPrizeType type, string idSuffix, ref DeathrollPlacePrize prize)
    {
        var isSelected = prize.Type == type;
        if (!ImGui.RadioButton($"{label}##DRPrize{type}_{idSuffix}", isSelected)) return false;
        prize = prize with { Type = type };
        return true;
    }

    private static bool DrawItemFields(string idSuffix, float fieldWidth, ref DeathrollPlacePrize prize)
    {
        var changed  = false;
        var itemId   = prize.ItemId;
        var itemName = prize.ItemName;
        ImGui.Spacing();
        ImGui.TextDisabled("Prize item");
        ImGui.SetNextItemWidth(fieldWidth);
        if (ItemSearchCombo.Draw($"##DRPrizeItemCombo_{idSuffix}", ref itemId, ref itemName))
        {
            prize   = prize with { ItemId = itemId, ItemName = itemName };
            changed = true;
        }

        var quantity = prize.ItemQuantity;
        ImGui.SetNextItemWidth(QuantityFieldWidth * ImGuiHelpers.GlobalScale);
        if (ImGui.InputInt($"Quantity##DRPrizeItemQuantity_{idSuffix}", ref quantity, 1, 10))
        {
            prize   = prize with { ItemQuantity = Math.Clamp(quantity, 1, DeathrollPlacePrize.MaxItemQuantity) };
            changed = true;
        }
        return changed;
    }

    private static bool DrawCustomTextField(string idSuffix, float fieldWidth, ref DeathrollPlacePrize prize)
    {
        var text = prize.CustomText;
        ImGui.Spacing();
        ImGui.TextDisabled($"Prize (max {DeathrollPlacePrize.MaxCustomTextLength} characters)");
        ImGui.SetNextItemWidth(fieldWidth);
        if (!ImGui.InputText($"##DRPrizeCustomText_{idSuffix}", ref text, DeathrollPlacePrize.MaxCustomTextLength)) return false;
        prize = prize with { CustomText = text };
        return true;
    }
}
