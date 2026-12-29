using System;
using System.Collections.Generic;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Services;
using MiniGamesEmporium.Config;
using MiniGamesEmporium.Games.DeathrollTournament.Models;
using MiniGamesEmporium.Games.DeathrollTournament.Services;
using MiniGamesEmporium.Games.DeathrollTournament.Utility;
using MiniGamesEmporium.IPC;

/// <summary>Pushes live Deathroll Tournament session state to GambaWhere over IPC.</summary>

namespace MiniGamesEmporium.Games.DeathrollTournament.IPC;

public sealed class DeathrollTournamentRules : IDisposable
{
    private static readonly string PluginName = GambaWhereIds.PluginNameFor(DeathrollGameIds.DisplayName);
    private const string Category = GambaWhereIds.Category;
    private const string Gate = "GambaWhere.SubmitRules";

    private const int MaxTextLength = 64;

    private static readonly TimeSpan PushInterval = TimeSpan.FromSeconds(5);
    private static readonly string[] TrimOrder = ["Join Keyword", "Bet Cost", "Bets Placed", "Boosted Pot"];

    private readonly ICallGateSubscriber<string, string, object, bool> _submitRules;
    private readonly IFramework _framework;
    private readonly IPluginLog _log;
    private readonly PluginConfiguration _config;
    private readonly DeathrollBettingService _bettingService;

    private DateTime _nextPushUtc;

    public DeathrollTournamentRules(
        IDalamudPluginInterface pluginInterface,
        IFramework framework,
        IPluginLog log,
        PluginConfiguration config,
        DeathrollBettingService bettingService)
    {
        _framework = framework;
        _log = log;
        _config = config;
        _bettingService = bettingService;
        _submitRules = pluginInterface.GetIpcSubscriber<string, string, object, bool>(Gate);

        _framework.Update += OnFrameworkUpdate;
        _nextPushUtc = DateTime.UtcNow;
    }

    public void Dispose()
    {
        _framework.Update -= OnFrameworkUpdate;
    }

    private void OnFrameworkUpdate(IFramework framework)
    {
        if (DateTime.UtcNow < _nextPushUtc) return;

        _nextPushUtc = DateTime.UtcNow + PushInterval;
        PushRules();
    }

    private void PushRules()
    {
        var payload = BuildPayload();
        if (payload == null) return;

        try
        {
            _submitRules.InvokeFunc(PluginName, Category, payload);
        }
        catch (Exception ex)
        {
            _log.Debug($"GambaWhere SubmitRules IPC unavailable: {ex.Message}");
        }
    }

    private GambaWhereRulesPayload? BuildPayload()
    {
        var session = _config.DeathrollSession;
        if (session == null) return null;

        var tournament = _config.DeathrollTournamentSession;
        var cfg = _config.DeathrollTournament;

        var players    = tournament?.PlayerCountAtStart ?? cfg.PaidPlayers.Count;
        var boostedPot = tournament?.BoostedPotAtStart ?? session.BoostedPot;
        var entryCost  = tournament?.EntryCostAtStart  ?? session.EntryCost;
        var totalPot   = DeathrollTournamentService.ComputeTotalPot(_config);

        var round = tournament == null ? "Registration" : tournament.CurrentRoundLabel();

        var isGilPrize = DeathrollTournamentService.IsGilPrize(_config);

        var payload = new GambaWhereRulesPayload();
        payload.Rules.Add(new GambaWhereRuleEntry { Label = "Game", Value = DeathrollGameIds.DisplayName });
        if (isGilPrize)
        {
            payload.Rules.Add(new GambaWhereRuleEntry { Label = "Total Pot", Value = totalPot });
            if (boostedPot > 0)
                payload.Rules.Add(new GambaWhereRuleEntry { Label = "Boosted Pot", Value = boostedPot });
        }
        AddPrizeRules(payload, isGilPrize);
        payload.Rules.Add(new GambaWhereRuleEntry { Label = "Entry Cost", Value = entryCost == 0 ? "Free" : entryCost });
        if (tournament == null && cfg.AutoJoinKeyword)
            payload.Rules.Add(new GambaWhereRuleEntry { Label = "Join Keyword", Value = cfg.JoinKeyword });
        payload.Rules.Add(new GambaWhereRuleEntry { Label = "Round", Value = round });
        payload.Rules.Add(new GambaWhereRuleEntry { Label = "Players Entered", Value = players });

        if (_bettingService.IsBettingEnabledForSession())
        {
            payload.Rules.Add(new GambaWhereRuleEntry { Label = "Betting Pot", Value = _bettingService.ComputeBettingPot() });
            payload.Rules.Add(new GambaWhereRuleEntry { Label = "Bet Cost", Value = _bettingService.GetBetUnit() });
            payload.Rules.Add(new GambaWhereRuleEntry { Label = "Bets Placed", Value = cfg.Bets.Count });
        }

        var spectatorUrl = GetSpectatorUrl();
        if (spectatorUrl != null)
            payload.Rules.Add(new GambaWhereRuleEntry { Label = "Spectator URL", Value = spectatorUrl });

        TrimToMaxRules(payload);
        return payload;
    }

    private void AddPrizeRules(GambaWhereRulesPayload payload, bool isGilPrize)
    {
        if (!DeathrollTournamentService.HasPlacePrizes(_config))
        {
            if (isGilPrize) return;
            var prizeLabel = DeathrollTournamentService.GetPrizeLabel(_config);
            var prizeText  = prizeLabel.Length == 0 ? "(not set)" : Shorten(prizeLabel);
            payload.Rules.Add(new GambaWhereRuleEntry { Label = "Prize", Value = prizeText });
            return;
        }

        for (var place = 1; place <= DeathrollPlacePrizes.PlaceCount; place++)
        {
            var placeLabel = DeathrollTournamentService.GetPlacePrizeLabel(_config, place);
            if (placeLabel.Length == 0) continue;
            payload.Rules.Add(new GambaWhereRuleEntry { Label = $"{DeathrollPodiumPlace.OrdinalFor(place)} Prize", Value = Shorten(placeLabel) });
        }
    }

    private static string Shorten(string text)
    {
        if (text.Length <= MaxTextLength) return text;
        return text[..(MaxTextLength - 1)] + "…";
    }

    private static void TrimToMaxRules(GambaWhereRulesPayload payload)
    {
        foreach (var label in TrimOrder)
        {
            if (payload.Rules.Count <= GambaWhereIds.MaxRules) return;
            payload.Rules.RemoveAll(r => string.Equals(r.Label, label, StringComparison.Ordinal));
        }
    }

    private string? GetSpectatorUrl()
    {
        var drt = _config.DeathrollTournament;
        return drt.WebMirrorEnabled
               && !string.IsNullOrWhiteSpace(drt.WebSessionId)
               && !string.IsNullOrWhiteSpace(drt.WebSpectatorUrl)
            ? drt.WebSpectatorUrl
            : null;
    }
}
