using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using MiniGamesEmporium.Config;
using MiniGamesEmporium.Games.DeathrollTournament.Actions;
using MiniGamesEmporium.Games.DeathrollTournament.Models;
using MiniGamesEmporium.Games.DeathrollTournament.Services;
using MiniGamesEmporium.Games.DeathrollTournament.State;
using MiniGamesEmporium.Games.DeathrollTournament.Utility;
using MiniGamesEmporium.Services;
using MiniGamesEmporium.UI.Components;
using System.Numerics;

/// <summary>Renders the Deathroll Tournament stats panel with pot totals and a donation row.</summary>

namespace MiniGamesEmporium.Games.DeathrollTournament.UI.Tabs;
public sealed class DeathrollStatsTab
{
    private readonly PluginConfiguration config;
    private readonly DeathrollTournamentService deathrollService;
    private readonly ChatQueueService chatQueue;
    private readonly HistoryService historyService;
    private int _donationInput = 0;

    public DeathrollStatsTab(PluginConfiguration config, DeathrollTournamentService deathrollService, ChatQueueService chatQueue, HistoryService historyService)
    {
        this.config           = config;
        this.deathrollService = deathrollService;
        this.chatQueue        = chatQueue;
        this.historyService   = historyService;
    }

    private static float ChildHeight(bool isGilPrize, bool hasPlacePrizes)
    {
        var rowH     = ImGui.GetTextLineHeight() + ImGui.GetStyle().CellPadding.Y * 2f;
        var inputH   = ImGui.GetFrameHeight()    + ImGui.GetStyle().CellPadding.Y * 2f;
        var rowCount = 3;
        if (isGilPrize) rowCount += 2;
        if (hasPlacePrizes) rowCount += DeathrollPlacePrizes.PlaceCount;
        if (!isGilPrize && !hasPlacePrizes) rowCount += 1;
        var height   = rowCount * rowH + ImGui.GetStyle().WindowPadding.Y * 2f + 4f;
        if (isGilPrize) height += inputH;
        return height;
    }

    public static float GetInlineHeight(bool isGilPrize, bool hasPlacePrizes) =>
        ChildHeight(isGilPrize, hasPlacePrizes) + ImGui.GetStyle().ItemSpacing.Y * 2f;

    public void DrawInline()
    {
        var totalPot      = this.deathrollService.ComputeTotalPot();
        var cfg           = this.config.DeathrollTournament;
        var activeSession = this.config.DeathrollSession;
        var tournament    = this.config.DeathrollTournamentSession;
        var entryCost  = tournament?.EntryCostAtStart  ?? activeSession?.EntryCost  ?? cfg.EntryCost;
        var boostedPot = tournament?.BoostedPotAtStart ?? activeSession?.BoostedPot ?? cfg.BoostedPot;
        var isGilPrize     = this.deathrollService.IsGilPrize();
        var hasPlacePrizes = this.deathrollService.HasPlacePrizes();
        ImGui.Spacing();
        using var child = ImRaii.Child("##DeathrollStatsPanel", new Vector2(-1, ChildHeight(isGilPrize, hasPlacePrizes)), true);
        if (!child.Success) return;
        using var table = ImRaii.Table("##DeathrollStatsTable", 3, ImGuiTableFlags.None, new Vector2(-1, 0));
        if (!table.Success) return;
        ImGui.TableSetupColumn("##DSLabel",  ImGuiTableColumnFlags.WidthStretch);
        ImGui.TableSetupColumn("##DSAction", ImGuiTableColumnFlags.WidthFixed, 130f);
        ImGui.TableSetupColumn("##DSValue",  ImGuiTableColumnFlags.WidthFixed, 180f);
        if (isGilPrize)
            DrawRow("Total Pot", $"{totalPot:N0} Gil", EmporiumNeonTheme.WinGold);
        DrawPrizeRows(isGilPrize, hasPlacePrizes);
        if (isGilPrize)
            DrawRow("Boosted Pot", $"{boostedPot:N0} Gil",         EmporiumNeonTheme.WinGold);
        DrawRow("Entry Cost",  $"{entryCost:N0} Gil",              EmporiumNeonTheme.DeathrollTournamentPink);
        var players = tournament?.PlayerCountAtStart ?? cfg.PaidPlayers.Count;
        DrawRow("Players",     players.ToString(),                  EmporiumNeonTheme.NeonCyan);
        DrawRow("Round",       GetRoundLabel(tournament),                          EmporiumNeonTheme.NeonMagenta);
        if (isGilPrize)
            DrawDonationRow();
    }

    private static string GetRoundLabel(DeathrollTournamentState? tournament)
    {
        if (tournament == null) return "Not started";
        if (tournament.IsThirdPlaceMatchActive) return tournament.CurrentRoundLabel();
        return $"Round {tournament.CurrentRoundIndex + 1} of {tournament.Rounds.Count}";
    }

    private void DrawPrizeRows(bool isGilPrize, bool hasPlacePrizes)
    {
        if (!hasPlacePrizes)
        {
            if (isGilPrize) return;
            DrawPrizeRow("Prize", this.deathrollService.GetPrizeLabel(), "(not set)");
            return;
        }

        for (var place = 1; place <= DeathrollPlacePrizes.PlaceCount; place++)
        {
            var heading = $"{DeathrollPodiumPlace.OrdinalFor(place)} Prize";
            DrawPrizeRow(heading, this.deathrollService.GetPlacePrizeLabel(place), "None");
        }
    }

    private static void DrawPrizeRow(string heading, string prizeLabel, string emptyText)
    {
        var text = prizeLabel.Length == 0 ? emptyText : prizeLabel;
        ImGui.TableNextRow();
        ImGui.TableSetColumnIndex(0);
        ImGui.TextDisabled(heading);
        ImGui.TableSetColumnIndex(2);
        var availableWidth = ImGui.GetContentRegionAvail().X;
        ImGui.TextColored(EmporiumNeonTheme.WinGold, UIHelper.FitText(text, availableWidth));
        var isShortened = ImGui.CalcTextSize(text).X > availableWidth;
        if (isShortened && ImGui.IsItemHovered())
            ImGui.SetTooltip(text);
    }

    private void DrawDonationRow()
    {
        ImGui.TableNextRow();
        ImGui.TableSetColumnIndex(0);
        ImGui.TextDisabled("Adjust Pot (Gil)");
        ImGui.TableSetColumnIndex(1);
        ImGui.SetNextItemWidth(-1f);
        ImGui.InputInt("##DRDonation", ref this._donationInput, 0, 0);
        ImGui.TableSetColumnIndex(2);
        {
            using var green = UIHelper.PushGreenButtonColours();
            if (UIHelper.IconTextButton(FontAwesomeIcon.Plus, "Add", "##DRAddDonation") && this._donationInput > 0)
            {
                AddDonation.Execute(this.config, this.historyService, this._donationInput);
                this._donationInput = 0;
            }
        }
        ImGui.SameLine();
        {
            using var red = UIHelper.PushRedButtonColours();
            if (UIHelper.IconTextButton(FontAwesomeIcon.Minus, "Remove", "##DRRemoveDonation") && this._donationInput > 0)
            {
                RemoveDonation.Execute(this.config, this.historyService, this._donationInput);
                this._donationInput = 0;
            }
        }
    }

    private static void DrawRow(string label, string value, Vector4 colour)
    {
        ImGui.TableNextRow();
        ImGui.TableSetColumnIndex(0);
        ImGui.TextDisabled(label);
        ImGui.TableSetColumnIndex(2);
        ImGui.TextColored(colour, value);
    }
}
