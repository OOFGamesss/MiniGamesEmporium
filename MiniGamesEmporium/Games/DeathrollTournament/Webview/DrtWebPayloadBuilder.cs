using System;
using System.Collections.Generic;
using System.Linq;
using MiniGamesEmporium.Config;
using MiniGamesEmporium.Games.DeathrollTournament.Models;
using MiniGamesEmporium.Games.DeathrollTournament.Services;
using MiniGamesEmporium.Games.DeathrollTournament.State;
using MiniGamesEmporium.Games.DeathrollTournament.Utility;
using MiniGamesEmporium.Services;

/// <summary>Builds the DrtWebStateDto wire payload from the live Deathroll Tournament config and state.</summary>

namespace MiniGamesEmporium.Games.DeathrollTournament.Webview;

public static class DrtWebPayloadBuilder
{
    private const int MaxRollLogEntries = 50;

    public static DrtWebStateDto Build(PluginConfiguration config)
    {
        var tournament = config.DeathrollTournamentSession;
        if (tournament != null)
            return BuildTournament(config, tournament);
        if (config.DeathrollSession != null)
            return BuildRegistration(config);
        return new DrtWebStateDto { Phase = "idle" };
    }

    private static DrtWebStateDto BuildRegistration(PluginConfiguration config)
    {
        var session = config.DeathrollSession!;
        var cfg     = config.DeathrollTournament;
        return new DrtWebStateDto
        {
            Phase     = "registration",
            EntryCost = session.EntryCost,
            Pot       = DeathrollTournamentService.ComputeTotalPot(config),
            Prize     = BuildPrize(config),
            Players   = BuildPlayers(cfg),
            Betting   = BuildRegistrationBetting(config),
            Prizes    = BuildPlacePrizes(config),
            JoinsPaused = session.JoinRequestsPaused,
        };
    }

    private static DrtWebStateDto BuildTournament(PluginConfiguration config, DeathrollTournamentState state)
    {
        var complete = state.TournamentWinner != null;
        var dto = new DrtWebStateDto
        {
            Phase     = complete ? "complete" : "tournament",
            EntryCost = state.EntryCostAtStart,
            Pot       = DeathrollTournamentService.ComputeTotalPot(config),
            Prize     = BuildPrize(config),
            Players   = BuildPlayers(config.DeathrollTournament),
            Bracket   = BuildBracket(state),
            Betting   = BuildTournamentBetting(state),
            Prizes    = BuildPlacePrizes(config),
        };
        if (complete)
        {
            dto.Winner = new DrtWebWinnerDto
            {
                Name      = PlayerInfoService.StripWorld(state.TournamentWinner!),
                PayoutGil = state.WinnerPayoutGil,
            };
            if (state.ThirdPlaceEnabledAtStart)
                dto.Podium = BuildPodium(config);
        }
        else
        {
            dto.ActiveMatch = BuildActiveMatch(state);
        }
        return dto;
    }

    private static List<DrtWebPlacePrizeDto> BuildPlacePrizes(PluginConfiguration config)
    {
        var prizes = new List<DrtWebPlacePrizeDto>();
        if (!DeathrollTournamentService.HasPlacePrizes(config)) return prizes;

        for (var place = 1; place <= DeathrollPlacePrizes.PlaceCount; place++)
        {
            var label = DeathrollTournamentService.GetPlacePrizeLabel(config, place);
            if (label.Length == 0) continue;
            prizes.Add(new DrtWebPlacePrizeDto
            {
                Place     = place,
                Type      = ToWireType(DeathrollTournamentService.GetPlacePrizeType(config, place)),
                Label     = label,
                Percent   = DeathrollTournamentService.GetPlacePrizePercent(config, place),
                GilAmount = DeathrollTournamentService.ComputePlacePrize(config, place),
            });
        }
        return prizes;
    }

    private static List<DrtWebPodiumPlaceDto> BuildPodium(PluginConfiguration config)
    {
        var podium = new List<DrtWebPodiumPlaceDto>();
        foreach (var place in DeathrollTournamentService.GetPodium(config))
        {
            podium.Add(new DrtWebPodiumPlaceDto
            {
                Place      = place.Place,
                Name       = PlayerInfoService.StripWorld(place.PlayerName),
                PrizeLabel = place.PrizeLabel,
                PrizeGil   = place.PrizeGil,
                PayoutGil  = place.PaidGil,
            });
        }
        return podium;
    }

    private static DrtWebPrizeDto BuildPrize(PluginConfiguration config)
    {
        return new DrtWebPrizeDto
        {
            Type      = ToWireType(DeathrollTournamentService.GetPlacePrizeType(config, 1)),
            Label     = DeathrollTournamentService.GetPlacePrizeLabel(config, 1),
            GilAmount = DeathrollTournamentService.ComputePlacePrize(config, 1),
        };
    }

    private static string ToWireType(DeathrollPrizeType prizeType)
    {
        if (prizeType == DeathrollPrizeType.Item) return "item";
        if (prizeType == DeathrollPrizeType.Custom) return "custom";
        return "gil";
    }

    private static List<DrtWebPlayerDto> BuildPlayers(Games.DeathrollTournament.Config.DeathrollTournamentConfig cfg)
    {
        return cfg.RegisteredPlayers.Select(entry =>
        {
            var name = PlayerInfoService.StripWorld(entry);
            return new DrtWebPlayerDto
            {
                Name     = name,
                Paid     = cfg.PaidPlayers.Any(p => PlayerInfoService.StripWorld(p).Equals(name, StringComparison.OrdinalIgnoreCase)),
                Unlinked = cfg.UnverifiedPlayers.Any(u => u.Equals(name, StringComparison.OrdinalIgnoreCase)),
            };
        }).ToList();
    }

    private static DrtWebBracketDto BuildBracket(DeathrollTournamentState state)
    {
        return new DrtWebBracketDto
        {
            BestOfPerRound    = state.BestOfPerRound.ToList(),
            CurrentRoundIndex = state.CurrentRoundIndex,
            CurrentMatchIndex = state.CurrentMatchIndex,
            Rounds            = state.Rounds
                .Select(round => round.Select(BuildMatch).ToList())
                .ToList(),
            ThirdPlaceMatch   = state.ThirdPlaceMatch == null ? null : BuildMatch(state.ThirdPlaceMatch),
            ThirdPlaceBestOf  = state.ThirdPlaceBestOfAtStart,
            ThirdPlaceActive  = state.IsThirdPlaceMatchActive,
        };
    }

    private static DrtWebMatchDto BuildMatch(BracketMatch match)
    {
        var p1Bye = DeathrollGameIds.IsBye(match.Player1);
        var p2Bye = DeathrollGameIds.IsBye(match.Player2);
        return new DrtWebMatchDto
        {
            P1       = p1Bye ? string.Empty : PlayerInfoService.StripWorld(match.Player1),
            P2       = p2Bye ? string.Empty : PlayerInfoService.StripWorld(match.Player2),
            Winner   = DeathrollGameIds.IsBye(match.Winner) ? string.Empty : PlayerInfoService.StripWorld(match.Winner),
            P1Wins   = match.Player1Wins,
            P2Wins   = match.Player2Wins,
            Resolved = match.IsResolved,
            P1Bye    = p1Bye,
            P2Bye    = p2Bye,
        };
    }

    private static DrtWebActiveMatchDto BuildActiveMatch(DeathrollTournamentState state)
    {
        return new DrtWebActiveMatchDto
        {
            Phase      = state.ActiveMatchPhase.ToString().ToLowerInvariant(),
            TurnPlayer = PlayerInfoService.StripWorld(state.CurrentTurnPlayerName),
            RollMax    = state.CurrentDeathrollMax,
            P1Wins     = state.ActiveMatchPlayer1Wins,
            P2Wins     = state.ActiveMatchPlayer2Wins,
            RollLog    = state.ActiveRollLog
                .Skip(Math.Max(0, state.ActiveRollLog.Count - MaxRollLogEntries))
                .Select(r => new DrtWebRollDto
                {
                    Player = PlayerInfoService.StripWorld(r.PlayerName),
                    Max    = r.RollMax,
                    Value  = r.RollValue,
                })
                .ToList(),
        };
    }

    private static DrtWebBettingDto BuildRegistrationBetting(PluginConfiguration config)
    {
        var session = config.DeathrollSession!;
        var cfg     = config.DeathrollTournament;
        if (!session.BettingEnabled) return new DrtWebBettingDto { Enabled = false };

        var confirmed = cfg.Bets
            .Where(b => b.IsPaid && !b.NeedsReview)
            .Select(b => new DrtWebBetDto
            {
                Bettor = PlayerInfoService.StripWorld(b.BettorName),
                Target = PlayerInfoService.StripWorld(b.TargetName),
            })
            .ToList();
        return new DrtWebBettingDto
        {
            Enabled       = true,
            BetUnit       = session.BetUnit,
            Pot           = session.BetUnit * confirmed.Count,
            ConfirmedBets = confirmed,
        };
    }

    private static DrtWebBettingDto BuildTournamentBetting(DeathrollTournamentState state)
    {
        if (!state.BettingEnabledAtStart) return new DrtWebBettingDto { Enabled = false };
        return new DrtWebBettingDto
        {
            Enabled       = true,
            BetUnit       = state.BetUnitAtStart,
            Pot           = state.BettingPotAtStart,
            ConfirmedBets = state.ConfirmedBets
                .Select(b => new DrtWebBetDto
                {
                    Bettor = PlayerInfoService.StripWorld(b.BettorName),
                    Target = PlayerInfoService.StripWorld(b.TargetName),
                })
                .ToList(),
            Payouts       = state.BetPayouts
                .Select(p => new DrtWebPayoutDto
                {
                    Bettor = PlayerInfoService.StripWorld(p.BettorName),
                    Share  = p.ShareGil,
                    Paid   = p.PaidGil,
                })
                .ToList(),
        };
    }
}
