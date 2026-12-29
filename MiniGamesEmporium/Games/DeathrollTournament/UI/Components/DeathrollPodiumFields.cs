using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using MiniGamesEmporium.Config;
using MiniGamesEmporium.Games.DeathrollTournament.Models;
using MiniGamesEmporium.Games.DeathrollTournament.Utility;
using MiniGamesEmporium.UI.Components;

namespace MiniGamesEmporium.Games.DeathrollTournament.UI.Components;

public static class DeathrollPodiumFields
{
    private const float PercentFieldWidth = 120f;

    public static void Draw(PluginConfiguration config, string imguiSuffix)
    {
        var cfg = config.DeathrollTournament;
        ImGui.TextDisabled("3rd Place");
        ImGui.Spacing();
        var thirdPlaceEnabled = cfg.ThirdPlaceMatchEnabled;
        if (ImGui.Checkbox($"3rd Place Match##DRThirdPlace_{imguiSuffix}", ref thirdPlaceEnabled))
        {
            cfg.ThirdPlaceMatchEnabled = thirdPlaceEnabled;
            config.Save();
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("The two semi-final losers play for 3rd place before the final.\nWith 3 players, the semi-final loser takes 3rd place without a match.");
        if (!thirdPlaceEnabled) return;

        ImGui.Spacing();
        ImGui.Indent();
        DrawSeparatePrizesToggle(config, imguiSuffix);
        if (cfg.HasSeparatePrizes())
            DrawPlacePrizes(config, imguiSuffix);
        ImGui.Unindent();
    }

    private static void DrawSeparatePrizesToggle(PluginConfiguration config, string imguiSuffix)
    {
        var cfg       = config.DeathrollTournament;
        var isEnabled = cfg.PrizeSplitEnabled;
        if (ImGui.Checkbox($"Separate Prizes for 1st, 2nd and 3rd##DRSplit_{imguiSuffix}", ref isEnabled))
        {
            cfg.PrizeSplitEnabled = isEnabled;
            config.Save();
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Gives each of the top three their own prize: a share of the pot, an item or a custom prize.\nWhen off, 1st place takes the whole prize.");
    }

    private static void DrawPlacePrizes(PluginConfiguration config, string imguiSuffix)
    {
        for (var place = 1; place <= DeathrollPlacePrizes.PlaceCount; place++)
        {
            ImGui.Spacing();
            DrawPlacePrize(config, place, imguiSuffix);
        }
        ImGui.Spacing();
        DrawGilTotal(config.DeathrollTournament.GetPlacePrizes());
    }

    private static void DrawPlacePrize(PluginConfiguration config, int place, string imguiSuffix)
    {
        var cfg       = config.DeathrollTournament;
        var prize     = cfg.GetPlacePrize(place);
        var idSuffix  = $"Place{place}_{imguiSuffix}";
        var allowNone = place != 1;

        ImGui.TextDisabled($"{DeathrollPodiumPlace.OrdinalFor(place)} Place");
        var changed = DeathrollPrizeFields.DrawTypePicker("Gil", idSuffix, allowNone, ref prize);
        changed |= DrawPercentField(idSuffix, ref prize);
        changed |= DeathrollPrizeFields.DrawItemOrCustomFields(idSuffix, -1f, ref prize);
        if (!changed) return;
        cfg.SetPlacePrize(place, prize);
        config.Save();
    }

    private static bool DrawPercentField(string idSuffix, ref DeathrollPlacePrize prize)
    {
        if (prize.Type != DeathrollPrizeType.Gil) return false;
        var percent = prize.Percent;
        ImGui.SetNextItemWidth(PercentFieldWidth * ImGuiHelpers.GlobalScale);
        if (!ImGui.InputInt($"% of the pot##DRPercent_{idSuffix}", ref percent, 1, 10)) return false;
        prize = prize with { Percent = Math.Clamp(percent, 0, 100) };
        return true;
    }

    private static void DrawGilTotal(IReadOnlyList<DeathrollPlacePrize> prizes)
    {
        if (!DeathrollPlacePrizes.HasGilPlace(prizes)) return;

        var total            = DeathrollPlacePrizes.TotalGilPercent(prizes);
        var mustTotalHundred = DeathrollPlacePrizes.IsGilOnly(prizes);
        var (text, colour)   = DescribeGilTotal(total, mustTotalHundred);
        ImGui.PushTextWrapPos(ImGui.GetContentRegionMax().X);
        ImGui.TextColored(colour, text);
        ImGui.PopTextWrapPos();
    }

    private static (string Text, Vector4 Colour) DescribeGilTotal(int total, bool mustTotalHundred)
    {
        if (total == 100) return ("Gil total: 100%", EmporiumNeonTheme.SuccessMint);
        if (total > 100) return ($"Gil total: {total}% - remove {total - 100}% to reach 100%.", EmporiumNeonTheme.WarnAmber);
        if (mustTotalHundred) return ($"Gil total: {total}% - add {100 - total}% to reach 100%.", EmporiumNeonTheme.WarnAmber);
        return ($"Gil total: {total}%. You keep the other {100 - total}% of the pot.", EmporiumNeonTheme.SuccessMint);
    }
}
