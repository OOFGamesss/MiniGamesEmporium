using System;
using Dalamud.Bindings.ImGui;
using MiniGamesEmporium.Config;

namespace MiniGamesEmporium.Games.DeathrollTournament.UI.Components;

public static class DeathrollThirdPlaceBestOfField
{
    public static void Draw(PluginConfiguration config, string imguiSuffix)
    {
        var cfg    = config.DeathrollTournament;
        var bestOf = cfg.ThirdPlaceBestOf;
        ImGui.SetNextItemWidth(120f);
        if (ImGui.InputInt($"3rd Place##DRBOThird_{imguiSuffix}", ref bestOf, 2, 2))
        {
            var oddBestOf        = bestOf % 2 == 0 ? bestOf + 1 : bestOf;
            cfg.ThirdPlaceBestOf = Math.Max(1, oddBestOf);
            config.Save();
        }
        var winsNeeded = cfg.ThirdPlaceBestOf / 2 + 1;
        ImGui.TextDisabled($"Best of {cfg.ThirdPlaceBestOf}  (need {winsNeeded} win(s))");
    }
}
