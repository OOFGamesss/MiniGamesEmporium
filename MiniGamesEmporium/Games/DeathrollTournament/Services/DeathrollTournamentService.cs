using MiniGamesEmporium.Config;
using MiniGamesEmporium.Games.DeathrollTournament.Models;
using MiniGamesEmporium.Games.DeathrollTournament.State;
using MiniGamesEmporium.Games.DeathrollTournament.Utility;
using MiniGamesEmporium.Services;
using MiniGamesEmporium.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using MiniGamesEmporium.Utility;


/// <summary>Manages the full lifecycle of a Deathroll Tournament session.</summary>

namespace MiniGamesEmporium.Games.DeathrollTournament.Services;
public sealed class DeathrollTournamentService
{
    private readonly PluginConfiguration config;
    private readonly HistoryService historyService;
    public event Action? SessionUpdated;
    public event Action? SessionStarted;
    public event Action<DeathrollTournamentState>? TournamentStarted;
    public event Action<string, string>? MatchStarted;
    public event Action? MatchCompleted;
    public event Action<string, long>? TournamentWon;
    public event Action? NextMatchCatchTriggered;
    public event Action<int>? OrderRollTied;
    public event Action<string>? OrderRollResolved;
    public event Action<string, int, int, int>? GameWon;
    public event Action<string, string, int, int>? MatchWon;

    public DeathrollTournamentService(PluginConfiguration config, HistoryService historyService)
    {
        this.config = config;
        this.historyService = historyService;
    }

    public bool IsSessionActive() => this.config.DeathrollSession != null;
    public bool HasActiveTournament() => this.config.DeathrollTournamentSession != null;
    public DeathrollTournamentState? GetState() => this.config.DeathrollTournamentSession;

    public void StartSession()
    {
        if (this.config.DeathrollSession != null) return;
        if (GetStartProblem() != null) return;
        var cfg = this.config.DeathrollTournament;
        cfg.PaidPlayers.Clear();
        this.config.DeathrollSession = new DeathrollSessionInfo
        {
            EntryCost       = cfg.EntryCost,
            BoostedPot      = cfg.BoostedPot,
            PrizeType       = cfg.PrizeType,
            PrizeItemName   = cfg.PrizeItemName,
            PrizeItemQuantity = cfg.PrizeItemQuantity,
            PrizeCustomText = cfg.PrizeCustomText,
            ThirdPlaceMatchEnabled = cfg.ThirdPlaceMatchEnabled,
            PlacePrizes            = GetPlacePrizes(this.config),
            BettingEnabled  = cfg.BettingEnabled,
            BetUnit         = cfg.BetUnit,
            StartedAt       = DateTime.UtcNow,
        };
        Save();
        SessionUpdated?.Invoke();
        SessionStarted?.Invoke();
    }

    public void StopSession()
    {
        RecordSessionHistory();
        this.config.DeathrollTournamentSession = null;
        this.config.DeathrollSession           = null;
        this.config.DeathrollTournament.RegisteredPlayers.Clear();
        this.config.DeathrollTournament.PaidPlayers.Clear();
        this.config.DeathrollTournament.UnverifiedPlayers.Clear();
        this.config.DeathrollTournament.PlayerBuyers.Clear();
        this.config.DeathrollTournament.Bets.Clear();
        this.config.DeathrollTournament.BettorCredit.Clear();
        Save();
        SessionUpdated?.Invoke();
    }

    private void RecordSessionHistory()
    {
        var session    = this.config.DeathrollSession;
        var tournament = this.config.DeathrollTournamentSession;
        if (session == null) return;
        var entryCost      = tournament?.EntryCostAtStart  ?? session.EntryCost;
        var boostedPot     = tournament?.BoostedPotAtStart ?? session.BoostedPot;
        var playerCount    = tournament?.PlayerCountAtStart ?? this.config.DeathrollTournament.PaidPlayers.Count;
        var amountInTrades = entryCost * playerCount;
        var totalPot       = amountInTrades + boostedPot;
        var winner         = tournament?.TournamentWinner ?? string.Empty;
        int? roundsPlayed  = null;
        int? matchesPlayed = null;
        if (tournament != null)
        {
            roundsPlayed   = tournament.Rounds.Count(r => r.Any(m => m.IsResolved && !DeathrollGameIds.IsBye(m.Player1) && !DeathrollGameIds.IsBye(m.Player2)));
            matchesPlayed  = tournament.Rounds.Sum(r => r.Count(m => m.IsResolved && !DeathrollGameIds.IsBye(m.Player1) && !DeathrollGameIds.IsBye(m.Player2)));
            if (tournament.ThirdPlaceMatch is { IsResolved: true }) matchesPlayed++;
            if (roundsPlayed == 0)  roundsPlayed  = null;
            if (matchesPlayed == 0) matchesPlayed = null;
        }
        this.historyService.AddSession(new SessionRecord
        {
            GameName       = DeathrollGameIds.DisplayName,
            Winner         = winner,
            BoostedPot     = boostedPot,
            AmountInTrades = amountInTrades,
            TotalPot       = totalPot,
            PlayersPlayed  = playerCount,
            RoundsPlayed   = roundsPlayed,
            MatchesPlayed  = matchesPlayed,
            Timestamp      = DateTime.UtcNow,
        });
    }

    public bool IsPaid(string playerEntry)
    {
        var name = PlayerInfoService.StripWorld(playerEntry);
        return this.config.DeathrollTournament.PaidPlayers
            .Any(p => PlayerInfoService.StripWorld(p).Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    public void MarkAsPaid(string playerEntry)
    {
        var name = PlayerInfoService.StripWorld(playerEntry);
        var list = this.config.DeathrollTournament.PaidPlayers;
        if (list.Any(p => PlayerInfoService.StripWorld(p).Equals(name, StringComparison.OrdinalIgnoreCase))) return;
        list.Add(name);
        Save();
        SessionUpdated?.Invoke();
    }

    public void TogglePaid(string playerEntry)
    {
        var name = PlayerInfoService.StripWorld(playerEntry);
        var list = this.config.DeathrollTournament.PaidPlayers;
        var existing = list.FirstOrDefault(p => PlayerInfoService.StripWorld(p).Equals(name, StringComparison.OrdinalIgnoreCase));
        if (existing != null)
            list.Remove(existing);
        else
            list.Add(name);
        Save();
        SessionUpdated?.Invoke();
    }

    public void TryAutoMarkPaid(string tradePartner, long gilReceived)
    {
        if (!IsSessionActive()) return;
        var entryCost = this.config.DeathrollSession?.EntryCost ?? this.config.DeathrollTournament.EntryCost;
        if (gilReceived < entryCost) return;
        var (match, buyerName) = ResolvePayingEntrant(tradePartner);
        if (match == null || IsPaid(match)) return;
        var transactionName = string.IsNullOrEmpty(buyerName)
            ? PlayerInfoService.StripWorld(match)
            : $"{PlayerInfoService.StripWorld(match)} (Paid by {buyerName})";
        this.historyService.AddTransaction(new TransactionRecord
        {
            PlayerName = transactionName,
            Amount     = (int)entryCost,
            Timestamp  = DateTime.UtcNow,
            GameName   = DeathrollGameIds.DisplayName,
        });
        MarkAsPaid(match);
    }

    public void HostPaysForPlayer(string playerEntry)
    {
        if (!IsSessionActive()) return;
        var name = PlayerInfoService.StripWorld(playerEntry);
        if (string.IsNullOrEmpty(name) || IsPaid(name)) return;
        var host = PlayerInfoService.GetHostFullName();
        if (string.IsNullOrEmpty(host)) return;
        var entryCost = this.config.DeathrollSession?.EntryCost ?? this.config.DeathrollTournament.EntryCost;

        this.config.DeathrollTournament.PlayerBuyers[name] = host;
        this.historyService.AddTransaction(new TransactionRecord
        {
            PlayerName = $"{name} (Paid by {host})",
            Amount     = (int)entryCost,
            Timestamp  = DateTime.UtcNow,
            GameName   = DeathrollGameIds.DisplayName,
        });
        MarkAsPaid(name);
    }

    private (string? match, string buyerName) ResolvePayingEntrant(string tradePartner)
    {
        var registered = this.config.DeathrollTournament.RegisteredPlayers;
        var match = registered.FirstOrDefault(p => NamesMatch(p, tradePartner));
        var buyerName = string.Empty;
        if (match == null)
        {
            foreach (var kv in this.config.DeathrollTournament.PlayerBuyers)
            {
                var buyerBase = PlayerInfoService.StripWorld(kv.Value);
                if (!buyerBase.Equals(tradePartner, StringComparison.OrdinalIgnoreCase)) continue;
                var candidate = registered.FirstOrDefault(p => PlayerInfoService.StripWorld(p).Equals(kv.Key, StringComparison.OrdinalIgnoreCase));
                if (candidate == null) continue;
                match = candidate;
                buyerName = tradePartner;
                break;
            }
        }
        return (match, buyerName);
    }

    public long GetEntryCostReservation(string tradePartner, long gilReceived)
    {
        if (!IsSessionActive()) return 0;
        var entryCost = this.config.DeathrollSession?.EntryCost ?? this.config.DeathrollTournament.EntryCost;
        if (gilReceived < entryCost) return 0;
        var (match, _) = ResolvePayingEntrant(tradePartner);
        if (match == null || IsPaid(match)) return 0;
        return entryCost;
    }

    public BracketMatch? GetCurrentMatch() => this.config.DeathrollTournamentSession?.CurrentMatch();

    public long ComputeTotalPot() => ComputeTotalPot(this.config);

    public static long ComputeTotalPot(PluginConfiguration config)
    {
        var tournament = config.DeathrollTournamentSession;
        if (tournament != null)
            return tournament.EntryCostAtStart * tournament.PlayerCountAtStart + tournament.BoostedPotAtStart + tournament.PotAdjustment;

        var session    = config.DeathrollSession;
        var cfg        = config.DeathrollTournament;
        var entryCost  = session?.EntryCost  ?? cfg.EntryCost;
        var boostedPot = session?.BoostedPot ?? cfg.BoostedPot;
        var adjustment = session?.PotAdjustment ?? 0L;
        return entryCost * cfg.PaidPlayers.Count + boostedPot + adjustment;
    }


    public bool IsGilPrize() => IsGilPrize(this.config);

    public static bool IsGilPrize(PluginConfiguration config) => DeathrollPlacePrizes.AnyPlaceWinsGil(GetPrizes(config));

    public bool HasPlacePrizes() => HasPlacePrizes(this.config);

    public static bool HasPlacePrizes(PluginConfiguration config) => GetPlacePrizes(config).Count > 0;

    private static List<DeathrollPlacePrize> GetPlacePrizes(PluginConfiguration config)
    {
        var tournament = config.DeathrollTournamentSession;
        if (tournament != null) return tournament.PlacePrizesAtStart;
        var session = config.DeathrollSession;
        if (session != null) return session.PlacePrizes;
        var cfg = config.DeathrollTournament;
        return cfg.HasSeparatePrizes() ? cfg.GetPlacePrizes() : [];
    }

    private static List<DeathrollPlacePrize> GetPrizes(PluginConfiguration config)
    {
        var placePrizes = GetPlacePrizes(config);
        if (placePrizes.Count > 0) return placePrizes;
        return [GetWinnerOnlyPrize(config), DeathrollPlacePrize.Nothing(), DeathrollPlacePrize.Nothing()];
    }

    private static DeathrollPlacePrize GetWinnerOnlyPrize(PluginConfiguration config)
    {
        var tournament = config.DeathrollTournamentSession;
        var session    = config.DeathrollSession;
        var cfg        = config.DeathrollTournament;
        return new DeathrollPlacePrize
        {
            Type         = tournament?.PrizeTypeAtStart         ?? session?.PrizeType         ?? cfg.PrizeType,
            Percent      = 100,
            ItemName     = tournament?.PrizeItemNameAtStart     ?? session?.PrizeItemName     ?? cfg.PrizeItemName,
            ItemQuantity = tournament?.PrizeItemQuantityAtStart ?? session?.PrizeItemQuantity ?? cfg.PrizeItemQuantity,
            CustomText   = tournament?.PrizeCustomTextAtStart   ?? session?.PrizeCustomText   ?? cfg.PrizeCustomText,
        };
    }

    public static DeathrollPrizeType GetPlacePrizeType(PluginConfiguration config, int place) => GetPrizes(config)[place - 1].Type;

    public static int GetPlacePrizePercent(PluginConfiguration config, int place)
    {
        var prize = GetPrizes(config)[place - 1];
        return prize.WinsGil() ? prize.Percent : 0;
    }

    public string GetPlacePrizeLabel(int place) => GetPlacePrizeLabel(this.config, place);

    public static string GetPlacePrizeLabel(PluginConfiguration config, int place)
    {
        var prize = GetPrizes(config)[place - 1];
        if (!prize.WinsGil()) return prize.ItemOrCustomLabel();

        var isPotStillGrowing = config.DeathrollTournamentSession == null;
        if (isPotStillGrowing && HasPlacePrizes(config)) return prize.Describe();
        return $"{ComputePlacePrize(config, place):N0} Gil";
    }

    public string GetPrizeLabel() => GetPrizeLabel(this.config);

    public static string GetPrizeLabel(PluginConfiguration config)
    {
        if (!HasPlacePrizes(config)) return GetPlacePrizeLabel(config, 1);
        if (DeathrollPlacePrizes.IsGilOnly(GetPrizes(config))) return BuildSharedPotLabel(config);
        return BuildSeparatePrizesLabel(config);
    }

    private static string BuildSharedPotLabel(PluginConfiguration config)
    {
        var shares = new List<string>();
        for (var place = 1; place <= DeathrollPlacePrizes.PlaceCount; place++)
        {
            var percent = GetPlacePrizePercent(config, place);
            if (percent <= 0) continue;
            shares.Add($"{DeathrollPodiumPlace.OrdinalFor(place)} {percent}%");
        }
        return $"{ComputeTotalPot(config):N0} Gil ({string.Join(", ", shares)})";
    }

    private static string BuildSeparatePrizesLabel(PluginConfiguration config)
    {
        var runnerUpPrizes = new List<string>();
        for (var place = 2; place <= DeathrollPlacePrizes.PlaceCount; place++)
        {
            var label = GetPlacePrizeLabel(config, place);
            if (label.Length == 0) continue;
            runnerUpPrizes.Add($"{DeathrollPodiumPlace.OrdinalFor(place)} {label}");
        }

        var winnerPrize = GetPlacePrizeLabel(config, 1);
        if (runnerUpPrizes.Count == 0) return winnerPrize;
        return $"{winnerPrize} ({string.Join(", ", runnerUpPrizes)})";
    }

    public string? GetStartProblem()
    {
        var cfg = this.config.DeathrollTournament;
        if (!cfg.HasSeparatePrizes()) return null;
        return DeathrollPlacePrizes.FindProblem(cfg.GetPlacePrizes());
    }

    public List<DeathrollPodiumPlace> GetPodium() => GetPodium(this.config);

    public static List<DeathrollPodiumPlace> GetPodium(PluginConfiguration config)
    {
        var podium = new List<DeathrollPodiumPlace>();
        var state  = config.DeathrollTournamentSession;
        if (state?.TournamentWinner == null) return podium;

        podium.Add(BuildPodiumPlace(config, state, 1, state.TournamentWinner, state.WinnerPayoutGil));
        if (!state.ThirdPlaceEnabledAtStart) return podium;

        if (!string.IsNullOrEmpty(state.SecondPlace))
            podium.Add(BuildPodiumPlace(config, state, 2, state.SecondPlace, state.SecondPlacePayoutGil));
        if (!string.IsNullOrEmpty(state.ThirdPlace))
            podium.Add(BuildPodiumPlace(config, state, 3, state.ThirdPlace, state.ThirdPlacePayoutGil));
        return podium;
    }

    private static DeathrollPodiumPlace BuildPodiumPlace(PluginConfiguration config, DeathrollTournamentState state, int place, string playerName, long paidGil)
    {
        var prizeType  = GetPlacePrizeType(config, place);
        var prizeGil   = ComputePlacePrize(config, place);
        var isEmptyPot = prizeType == DeathrollPrizeType.Gil && prizeGil <= 0;
        return new DeathrollPodiumPlace
        {
            Place        = place,
            PlayerName   = playerName,
            PrizeType    = prizeType,
            PrizeLabel   = isEmptyPot ? string.Empty : GetPlacePrizeLabel(config, place),
            PrizeGil     = prizeGil,
            PaidGil      = paidGil,
            IsPrizeGiven = state.PlacesGivenPrize.Contains(place),
        };
    }

    public static long ComputePlacePrize(PluginConfiguration config, int place)
        => DeathrollPlacePrizes.GilShareFor(GetPrizes(config), place, ComputeTotalPot(config));

    public void SetPrizeGiven(int place, bool isGiven)
    {
        var state = this.config.DeathrollTournamentSession;
        if (state?.TournamentWinner == null) return;
        state.PlacesGivenPrize.Remove(place);
        if (isGiven) state.PlacesGivenPrize.Add(place);
        Save();
    }

    public long GetRemainingPrize(int place)
    {
        var podiumPlace = GetPodium().FirstOrDefault(p => p.Place == place);
        if (podiumPlace == null) return 0;
        return Math.Max(0L, podiumPlace.PrizeGil - podiumPlace.PaidGil);
    }

    public long TryRecordWinnerPayout(string partnerName, long amountSent)
    {
        var state = this.config.DeathrollTournamentSession;
        if (state?.TournamentWinner == null) return amountSent;

        var podiumPlace = GetPodium().FirstOrDefault(p => IsPaidPlaceFor(p, partnerName));
        if (podiumPlace == null) return amountSent;

        var prizeAmount = amountSent;
        if (HasOutstandingBetPayout(state, partnerName))
        {
            var remainingPrize = Math.Max(0L, podiumPlace.PrizeGil - podiumPlace.PaidGil);
            prizeAmount = Math.Min(amountSent, remainingPrize);
        }
        if (prizeAmount <= 0) return amountSent;

        RecordPlacePayout(state, podiumPlace, prizeAmount);
        Save();
        SessionUpdated?.Invoke();
        return amountSent - prizeAmount;
    }

    private static bool IsPaidPlaceFor(DeathrollPodiumPlace podiumPlace, string partnerName)
    {
        if (podiumPlace.PrizeType != DeathrollPrizeType.Gil) return false;
        if (podiumPlace.Place != 1 && podiumPlace.PrizeGil <= 0) return false;
        return PlayerInfoService.StripWorld(podiumPlace.PlayerName).Equals(partnerName, StringComparison.OrdinalIgnoreCase);
    }

    private static bool HasOutstandingBetPayout(DeathrollTournamentState state, string playerName)
    {
        return state.BetPayouts.Any(p => p.PaidGil < p.ShareGil && NamesMatch(p.BettorName, playerName));
    }

    private void RecordPlacePayout(DeathrollTournamentState state, DeathrollPodiumPlace podiumPlace, long amount)
    {
        var totalPaid = podiumPlace.PaidGil + amount;
        switch (podiumPlace.Place)
        {
            case 1:
                state.WinnerPayoutGil     = totalPaid;
                state.PayoutTransactionId = PayoutTransactionRecorder.Record(
                    this.historyService, DeathrollGameIds.DisplayName, podiumPlace.PlayerName, totalPaid, state.PayoutTransactionId);
                break;
            case 2:
                state.SecondPlacePayoutGil           = totalPaid;
                state.SecondPlacePayoutTransactionId = PayoutTransactionRecorder.Record(
                    this.historyService, DeathrollGameIds.DisplayName, podiumPlace.PlayerName, totalPaid, state.SecondPlacePayoutTransactionId, "2nd Place Payout");
                break;
            case 3:
                state.ThirdPlacePayoutGil           = totalPaid;
                state.ThirdPlacePayoutTransactionId = PayoutTransactionRecorder.Record(
                    this.historyService, DeathrollGameIds.DisplayName, podiumPlace.PlayerName, totalPaid, state.ThirdPlacePayoutTransactionId, "3rd Place Payout");
                break;
        }
    }

    public List<string> GetUnpaidRegisteredPlayers()
    {
        return this.config.DeathrollTournament.RegisteredPlayers
            .Where(p => !IsPaid(p))
            .Select(PlayerInfoService.StripWorld)
            .ToList();
    }

    public bool AreJoinRequestsPaused() => this.config.DeathrollSession?.JoinRequestsPaused == true;

    public void PauseJoinRequests() => SetJoinRequestsPaused(true);

    public void ResumeJoinRequests() => SetJoinRequestsPaused(false);

    private void SetJoinRequestsPaused(bool isPaused)
    {
        var session = this.config.DeathrollSession;
        if (session == null) return;
        session.JoinRequestsPaused = isPaused;
        Save();
    }

    public void AddPlayer(string playerEntry)
    {
        if (string.IsNullOrWhiteSpace(playerEntry)) return;
        var name = PlayerInfoService.StripWorld(playerEntry.Trim());
        var list = this.config.DeathrollTournament.RegisteredPlayers;
        if (list.Any(p => PlayerInfoService.StripWorld(p).Equals(name, StringComparison.OrdinalIgnoreCase))) return;
        list.Add(playerEntry.Trim());
        AutoMarkPaidIfFree(playerEntry);
        Save();
    }

    public void RemovePlayer(int index)
    {
        var list = this.config.DeathrollTournament.RegisteredPlayers;
        if (index < 0 || index >= list.Count) return;
        var name = PlayerInfoService.StripWorld(list[index]);
        this.config.DeathrollTournament.PlayerBuyers.Remove(name);
        list.RemoveAt(index);
        Save();
    }
    public void SetPlayerBuyer(string playerEntry, string buyerName)
    {
        if (string.IsNullOrWhiteSpace(buyerName)) return;
        var name = PlayerInfoService.StripWorld(playerEntry);
        this.config.DeathrollTournament.PlayerBuyers[name] = buyerName.Trim();
        Save();
        SessionUpdated?.Invoke();
    }
    public string GetPlayerBuyer(string playerEntry)
    {
        var name = PlayerInfoService.StripWorld(playerEntry);
        return this.config.DeathrollTournament.PlayerBuyers.TryGetValue(name, out var buyer) ? buyer : string.Empty;
    }
    public void ClearPlayerBuyer(string playerEntry)
    {
        var name = PlayerInfoService.StripWorld(playerEntry);
        if (!this.config.DeathrollTournament.PlayerBuyers.Remove(name)) return;
        Save();
        SessionUpdated?.Invoke();
    }

    public bool IsPlayerVerified(string playerEntry)
    {
        var name = PlayerInfoService.StripWorld(playerEntry);
        return !this.config.DeathrollTournament.UnverifiedPlayers
            .Any(u => u.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    public void AddPreSignupPlayer(string name)
    {
        var trimmed = name.Trim();
        if (string.IsNullOrWhiteSpace(trimmed)) return;
        var list = this.config.DeathrollTournament.RegisteredPlayers;
        if (list.Any(p => PlayerInfoService.StripWorld(p).Equals(trimmed, StringComparison.OrdinalIgnoreCase))) return;
        list.Add(trimmed);
        this.config.DeathrollTournament.UnverifiedPlayers.Add(trimmed);
        AutoMarkPaidIfFree(trimmed);
        Save();
    }

    private void AutoMarkPaidIfFree(string playerEntry)
    {
        var entryCost = this.config.DeathrollSession?.EntryCost ?? this.config.DeathrollTournament.EntryCost;
        if (entryCost != 0) return;
        var name = PlayerInfoService.StripWorld(playerEntry);
        var paid = this.config.DeathrollTournament.PaidPlayers;
        if (paid.Any(p => PlayerInfoService.StripWorld(p).Equals(name, StringComparison.OrdinalIgnoreCase))) return;
        paid.Add(name);
    }

    public void LinkPlayer(int index, string nearbyEntry)
    {
        var list = this.config.DeathrollTournament.RegisteredPlayers;
        if (index < 0 || index >= list.Count) return;
        var oldName = PlayerInfoService.StripWorld(list[index]);
        var newName = PlayerInfoService.StripWorld(nearbyEntry.Trim());
        list[index] = nearbyEntry.Trim();
        var paid    = this.config.DeathrollTournament.PaidPlayers;
        var paidIdx = paid.FindIndex(p => PlayerInfoService.StripWorld(p).Equals(oldName, StringComparison.OrdinalIgnoreCase));
        if (paidIdx >= 0) paid[paidIdx] = newName;
        var buyers = this.config.DeathrollTournament.PlayerBuyers;
        if (buyers.TryGetValue(oldName, out var buyer))
        {
            buyers.Remove(oldName);
            buyers[newName] = buyer;
        }
        this.config.DeathrollTournament.UnverifiedPlayers
            .RemoveAll(u => u.Equals(oldName, StringComparison.OrdinalIgnoreCase));
        Save();
        SessionUpdated?.Invoke();
    }

    public int GetUnverifiedCount()
        => this.config.DeathrollTournament.UnverifiedPlayers.Count;

    public List<string> GetUnverifiedRegisteredPlayers()
    {
        return this.config.DeathrollTournament.RegisteredPlayers
            .Where(p => !IsPlayerVerified(p))
            .Select(PlayerInfoService.StripWorld)
            .ToList();
    }

    public void MovePlayerUp(int index)
    {
        var list = this.config.DeathrollTournament.RegisteredPlayers;
        if (index <= 0 || index >= list.Count) return;
        (list[index], list[index - 1]) = (list[index - 1], list[index]);
        Save();
    }

    public void MovePlayerDown(int index)
    {
        var list = this.config.DeathrollTournament.RegisteredPlayers;
        if (index < 0 || index >= list.Count - 1) return;
        (list[index], list[index + 1]) = (list[index + 1], list[index]);
        Save();
    }

    public void ShufflePlayers()
    {
        var list = this.config.DeathrollTournament.RegisteredPlayers;
        var rng = new Random();
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
        Save();
    }

    public void StartTournament()
    {
        if (this.config.DeathrollTournamentSession != null) return;
        var cfg           = this.config.DeathrollTournament;
        var activeSession = this.config.DeathrollSession;
        var players = cfg.RegisteredPlayers.Where(IsPaid).ToList();
        if (players.Count < 2) return;
        var thirdPlaceEnabled = activeSession?.ThirdPlaceMatchEnabled ?? cfg.ThirdPlaceMatchEnabled;
        var placePrizes       = GetPlacePrizes(this.config);
        var hasThirdPlace     = players.Count >= 3;
        if (placePrizes.Count > 0 && !hasThirdPlace) placePrizes = DeathrollPlacePrizes.WithoutThirdPlace(placePrizes);
        var rounds = GenerateBracket(players, thirdPlaceEnabled);
        var bestOf = cfg.BestOfPerRound.ToList();
        var state = new DeathrollTournamentState
        {
            EntryCostAtStart        = activeSession?.EntryCost  ?? cfg.EntryCost,
            BoostedPotAtStart       = activeSession?.BoostedPot ?? cfg.BoostedPot,
            PrizeTypeAtStart        = activeSession?.PrizeType       ?? cfg.PrizeType,
            PrizeItemNameAtStart    = activeSession?.PrizeItemName   ?? cfg.PrizeItemName,
            PrizeItemQuantityAtStart = activeSession?.PrizeItemQuantity ?? cfg.PrizeItemQuantity,
            PrizeCustomTextAtStart  = activeSession?.PrizeCustomText ?? cfg.PrizeCustomText,
            PlayerCountAtStart      = players.Count,
            StartedAt               = DateTime.UtcNow,
            Rounds                  = rounds,
            BestOfPerRound          = bestOf,
            ThirdPlaceEnabledAtStart  = thirdPlaceEnabled,
            ThirdPlaceBestOfAtStart   = Math.Max(1, cfg.ThirdPlaceBestOf),
            ThirdPlaceMatch           = thirdPlaceEnabled && players.Count >= 4 ? new BracketMatch() : null,
            PlacePrizesAtStart        = placePrizes.ToList(),
        };
        PositionToNextActiveMatch(state);
        TournamentStarted?.Invoke(state);
        this.config.DeathrollTournamentSession = state;
        Save();
        SessionUpdated?.Invoke();
    }

    public void StopTournament()
    {
        this.config.DeathrollTournamentSession = null;
        Save();
        SessionUpdated?.Invoke();
    }

    public void StartCurrentMatch()
    {
        var state = this.config.DeathrollTournamentSession;
        if (state == null || state.ActiveMatchPhase != MatchPhase.NotStarted) return;
        var match = state.CurrentMatch();
        state.ActiveMatchPhase   = MatchPhase.DeterminingOrder;
        state.OrderRollPlayer1   = 0;
        state.OrderRollPlayer2   = 0;
        state.LastOrderTiedValue = 0;
        Save();
        SessionUpdated?.Invoke();
        if (match != null) MatchStarted?.Invoke(match.Player1, match.Player2);
    }

    public void StartNextGame()
    {
        var state = this.config.DeathrollTournamentSession;
        if (state == null || state.ActiveMatchPhase != MatchPhase.GameOver) return;
        state.ActiveMatchPhase        = MatchPhase.DeterminingOrder;
        state.OrderRollPlayer1        = 0;
        state.OrderRollPlayer2        = 0;
        state.LastOrderTiedValue      = 0;
        state.ActiveRollLog           = new();
        state.CurrentDeathrollMax     = 0;
        state.CurrentTurnPlayerName   = string.Empty;
        Save();
        SessionUpdated?.Invoke();
    }

    public void MoveToNextMatch()
    {
        var state = this.config.DeathrollTournamentSession;
        if (state == null || state.ActiveMatchPhase != MatchPhase.MatchComplete) return;
        PositionToNextActiveMatch(state);
        ResetActiveMatchState(state);
        Save();
        SessionUpdated?.Invoke();
    }

    public void ManuallySetWinner(string playerEntry)
    {
        var state = this.config.DeathrollTournamentSession;
        if (state == null) return;
        var match = state.CurrentMatch();
        if (match == null || match.IsResolved) return;
        SetMatchWinner(state, match, playerEntry);
        Save();
        SessionUpdated?.Invoke();
    }

    public void SwapPlayerInBracket(int roundIdx, int matchIdx, bool isPlayer1, string newPlayer)
    {
        var state = this.config.DeathrollTournamentSession;
        if (state == null) return;
        if (roundIdx >= state.Rounds.Count || matchIdx >= state.Rounds[roundIdx].Count) return;
        var match     = state.Rounds[roundIdx][matchIdx];
        var oldPlayer = isPlayer1 ? match.Player1 : match.Player2;
        if (string.IsNullOrEmpty(oldPlayer) || NamesMatch(oldPlayer, newPlayer)) return;
        if (isPlayer1) match.Player1 = newPlayer;
        else           match.Player2 = newPlayer;
        if (!string.IsNullOrEmpty(match.Winner) && NamesMatch(match.Winner, oldPlayer))
            match.Winner = newPlayer;
        for (var r = roundIdx + 1; r < state.Rounds.Count; r++)
            foreach (var m in state.Rounds[r])
                ReplaceInMatch(m, oldPlayer, newPlayer);
        if (roundIdx < state.Rounds.Count - 1)
            ReplaceInThirdPlace(state, oldPlayer, newPlayer);
        if (!string.IsNullOrEmpty(state.CurrentTurnPlayerName) && NamesMatch(state.CurrentTurnPlayerName, oldPlayer))
            state.CurrentTurnPlayerName = newPlayer;
        Save();
        SessionUpdated?.Invoke();
    }

    public void SwapPlayerInThirdPlaceMatch(bool isPlayer1, string newPlayer)
    {
        var state = this.config.DeathrollTournamentSession;
        var match = state?.ThirdPlaceMatch;
        if (state == null || match == null) return;
        var oldPlayer = isPlayer1 ? match.Player1 : match.Player2;
        if (string.IsNullOrEmpty(oldPlayer) || NamesMatch(oldPlayer, newPlayer)) return;
        ReplaceInThirdPlace(state, oldPlayer, newPlayer);
        if (state.IsThirdPlaceMatchActive && NamesMatch(state.CurrentTurnPlayerName, oldPlayer))
            state.CurrentTurnPlayerName = newPlayer;
        Save();
        SessionUpdated?.Invoke();
    }

    private static void ReplaceInThirdPlace(DeathrollTournamentState state, string oldPlayer, string newPlayer)
    {
        if (state.ThirdPlaceMatch != null)
            ReplaceInMatch(state.ThirdPlaceMatch, oldPlayer, newPlayer);
        if (!string.IsNullOrEmpty(state.ThirdPlace) && NamesMatch(state.ThirdPlace, oldPlayer))
            state.ThirdPlace = newPlayer;
    }

    private static void ReplaceInMatch(BracketMatch match, string oldPlayer, string newPlayer)
    {
        if (NamesMatch(match.Player1, oldPlayer)) match.Player1 = newPlayer;
        if (NamesMatch(match.Player2, oldPlayer)) match.Player2 = newPlayer;
        if (!string.IsNullOrEmpty(match.Winner) && NamesMatch(match.Winner, oldPlayer))
            match.Winner = newPlayer;
    }

    public void ManuallyAddRoundWin(string playerEntry)
    {
        var state = this.config.DeathrollTournamentSession;
        if (state == null) return;
        var match = state.CurrentMatch();
        if (match == null || match.IsResolved || state.ActiveMatchPhase == MatchPhase.MatchComplete) return;
        var winnerIsP1 = NamesMatch(playerEntry, match.Player1);
        if (winnerIsP1)
            state.ActiveMatchPlayer1Wins++;
        else
            state.ActiveMatchPlayer2Wins++;
        var bestOf     = state.CurrentBestOf();
        var winsNeeded = bestOf / 2 + 1;
        if (state.ActiveMatchPlayer1Wins >= winsNeeded)
            SetMatchWinner(state, match, match.Player1);
        else if (state.ActiveMatchPlayer2Wins >= winsNeeded)
            SetMatchWinner(state, match, match.Player2);
        else
        {
            var winner     = winnerIsP1 ? match.Player1 : match.Player2;
            var winnerWins = winnerIsP1 ? state.ActiveMatchPlayer1Wins : state.ActiveMatchPlayer2Wins;
            var loserWins  = winnerIsP1 ? state.ActiveMatchPlayer2Wins : state.ActiveMatchPlayer1Wins;
            var gamesLeft  = bestOf - (state.ActiveMatchPlayer1Wins + state.ActiveMatchPlayer2Wins);
            GameWon?.Invoke(winner, winnerWins, loserWins, gamesLeft);
            state.ActiveMatchPhase      = MatchPhase.DeterminingOrder;
            state.OrderRollPlayer1      = 0;
            state.OrderRollPlayer2      = 0;
            state.LastOrderTiedValue    = 0;
            state.ActiveRollLog         = new();
            state.CurrentDeathrollMax   = 0;
            state.CurrentTurnPlayerName = string.Empty;
        }
        Save();
        SessionUpdated?.Invoke();
    }

    public void TryRecordRoll(string senderName, int rollValue, int rollMax)
    {
        var state = this.config.DeathrollTournamentSession;
        if (state == null) return;
        if (state.ActiveMatchPhase == MatchPhase.DeterminingOrder)
            HandleOrderRoll(state, senderName, rollValue, rollMax);
        else if (state.ActiveMatchPhase == MatchPhase.Deathrolling)
            HandleDeathRoll(state, senderName, rollValue, rollMax);
    }

    public bool TryCatchNextMatchOrderRoll(string senderName, int rollValue, int rollMax)
    {
        if (!this.config.DeathrollTournament.AutoCatchNextRound) return false;
        if (rollMax != 10) return false;
        var state = this.config.DeathrollTournamentSession;
        if (state == null || state.ActiveMatchPhase != MatchPhase.MatchComplete) return false;
        if (state.TournamentWinner != null) return false;
        var nextMatch = FindNextMatch(state);
        if (nextMatch == null) return false;
        if (!NamesMatch(senderName, nextMatch.Player1) && !NamesMatch(senderName, nextMatch.Player2)) return false;
        NextMatchCatchTriggered?.Invoke();
        MoveToNextMatch();
        StartCurrentMatch();
        TryRecordRoll(senderName, rollValue, rollMax);
        return true;
    }

    public bool TryCatchNextGameOrderRoll(string senderName, int rollValue, int rollMax)
    {
        if (!this.config.DeathrollTournament.AutoCatchNextRound) return false;
        if (rollMax != 10) return false;
        var state = this.config.DeathrollTournamentSession;
        if (state == null || state.ActiveMatchPhase != MatchPhase.GameOver) return false;
        var match = state.CurrentMatch();
        if (match == null || match.IsResolved) return false;
        if (!NamesMatch(senderName, match.Player1) && !NamesMatch(senderName, match.Player2)) return false;
        StartNextGame();
        TryRecordRoll(senderName, rollValue, rollMax);
        return true;
    }

    private void HandleOrderRoll(DeathrollTournamentState state, string senderName, int rollValue, int rollMax)
    {
        if (rollMax != 10) return;
        var match = state.CurrentMatch();
        if (match == null) return;
        var p1 = PlayerInfoService.StripWorld(match.Player1);
        var p2 = PlayerInfoService.StripWorld(match.Player2);
        if (NamesMatch(senderName, p1) && state.OrderRollPlayer1 == 0)
            state.OrderRollPlayer1 = rollValue;
        else if (NamesMatch(senderName, p2) && state.OrderRollPlayer2 == 0)
            state.OrderRollPlayer2 = rollValue;
        else
            return;
        if (state.OrderRollPlayer1 != 0 && state.OrderRollPlayer2 != 0)
        {
            if (state.OrderRollPlayer1 == state.OrderRollPlayer2)
            {
                var tiedValue = state.OrderRollPlayer1;
                state.OrderRollPlayer1   = 0;
                state.OrderRollPlayer2   = 0;
                state.LastOrderTiedValue = tiedValue;
                Save();
                SessionUpdated?.Invoke();
                OrderRollTied?.Invoke(tiedValue);
                return;
            }
            state.LastOrderTiedValue = 0;
            FinaliseOrderRolls(state, match);
            Save();
            SessionUpdated?.Invoke();
            OrderRollResolved?.Invoke(state.CurrentTurnPlayerName);
            return;
        }
        Save();
        SessionUpdated?.Invoke();
    }

    private static void FinaliseOrderRolls(DeathrollTournamentState state, BracketMatch match)
    {
        var p1GoesFirst = state.OrderRollPlayer1 >= state.OrderRollPlayer2;
        state.CurrentTurnPlayerName   = p1GoesFirst ? match.Player1 : match.Player2;
        state.CurrentDeathrollMax     = 0;
        state.ActiveMatchPhase        = MatchPhase.Deathrolling;
    }

    private void HandleDeathRoll(DeathrollTournamentState state, string senderName, int rollValue, int rollMax)
    {
        if (!NamesMatch(senderName, state.CurrentTurnPlayerName)) return;
        if (state.CurrentDeathrollMax == 0 && rollMax != 0) return;
        if (state.CurrentDeathrollMax != 0 && rollMax != state.CurrentDeathrollMax) return;
        var match = state.CurrentMatch();
        if (match == null) return;
        state.ActiveRollLog.Add(new DeathrollEntry
        {
            PlayerName = PlayerInfoService.StripWorld(state.CurrentTurnPlayerName),
            RollMax    = state.CurrentDeathrollMax == 0 ? 1000 : state.CurrentDeathrollMax,
            RollValue  = rollValue,
        });
        if (rollValue == 1)
            HandleGameLoss(state, match);
        else
            SwitchTurn(state, match, rollValue);
        Save();
        SessionUpdated?.Invoke();
    }

    private static void SwitchTurn(DeathrollTournamentState state, BracketMatch match, int newMax)
    {
        var wasP1 = NamesMatch(state.CurrentTurnPlayerName, match.Player1);
        state.CurrentDeathrollMax   = newMax;
        state.CurrentTurnPlayerName = wasP1 ? match.Player2 : match.Player1;
    }

    private void HandleGameLoss(DeathrollTournamentState state, BracketMatch match)
    {
        var loserIsP1 = NamesMatch(state.CurrentTurnPlayerName, match.Player1);
        if (loserIsP1)
            state.ActiveMatchPlayer2Wins++;
        else
            state.ActiveMatchPlayer1Wins++;
        var bestOf      = state.CurrentBestOf();
        var winsNeeded  = bestOf / 2 + 1;
        if (state.ActiveMatchPlayer1Wins >= winsNeeded)
            SetMatchWinner(state, match, match.Player1);
        else if (state.ActiveMatchPlayer2Wins >= winsNeeded)
            SetMatchWinner(state, match, match.Player2);
        else
        {
            state.ActiveMatchPhase = MatchPhase.GameOver;
            var roundWinner = loserIsP1 ? match.Player2 : match.Player1;
            var winnerWins  = loserIsP1 ? state.ActiveMatchPlayer2Wins : state.ActiveMatchPlayer1Wins;
            var loserWins   = loserIsP1 ? state.ActiveMatchPlayer1Wins : state.ActiveMatchPlayer2Wins;
            var gamesLeft   = bestOf - (state.ActiveMatchPlayer1Wins + state.ActiveMatchPlayer2Wins);
            GameWon?.Invoke(roundWinner, winnerWins, loserWins, gamesLeft);
        }
    }

    private void SetMatchWinner(DeathrollTournamentState state, BracketMatch match, string winner)
    {
        var loser        = NamesMatch(winner, match.Player1) ? match.Player2 : match.Player1;
        var winnerIsP1   = NamesMatch(winner, match.Player1);
        var winnerWins   = winnerIsP1 ? state.ActiveMatchPlayer1Wins : state.ActiveMatchPlayer2Wins;
        var loserWins    = winnerIsP1 ? state.ActiveMatchPlayer2Wins : state.ActiveMatchPlayer1Wins;
        match.Winner      = winner;
        match.Player1Wins = state.ActiveMatchPlayer1Wins;
        match.Player2Wins = state.ActiveMatchPlayer2Wins;
        match.IsResolved  = true;
        state.ActiveMatchPhase = MatchPhase.MatchComplete;
        if (state.IsThirdPlaceMatchActive)
        {
            state.ThirdPlace = winner;
            MatchWon?.Invoke(winner, loser, winnerWins, loserWins);
            MatchCompleted?.Invoke();
            return;
        }
        var roundIdx  = state.CurrentRoundIndex;
        var matchIdx  = state.CurrentMatchIndex;
        AdvanceWinner(state.Rounds, roundIdx, matchIdx, winner);
        PlaceSemiFinalLoser(state, roundIdx, matchIdx, loser);
        MatchWon?.Invoke(winner, loser, winnerWins, loserWins);
        if (roundIdx + 1 >= state.Rounds.Count || state.Rounds[roundIdx + 1].All(m => m.IsResolved))
        {
            if (FindNextActiveMatch(state) == null)
            {
                state.SecondPlace      = loser;
                state.TournamentWinner = winner;
                TournamentWon?.Invoke(winner, ComputeTotalPot());
                return;
            }
        }
        MatchCompleted?.Invoke();
    }

    private static void PlaceSemiFinalLoser(DeathrollTournamentState state, int roundIdx, int matchIdx, string loser)
    {
        if (!state.ThirdPlaceEnabledAtStart) return;
        var semiFinalRoundIdx = state.Rounds.Count - 2;
        if (roundIdx != semiFinalRoundIdx) return;
        if (state.ThirdPlaceMatch == null)
        {
            state.ThirdPlace = loser;
            return;
        }
        if (matchIdx == 0)
            state.ThirdPlaceMatch.Player1 = loser;
        else
            state.ThirdPlaceMatch.Player2 = loser;
    }

    private static void AdvanceWinner(List<List<BracketMatch>> rounds, int fromRound, int fromMatch, string winner)
    {
        if (fromRound + 1 >= rounds.Count) return;
        var nextMatch = rounds[fromRound + 1][fromMatch / 2];
        if (fromMatch % 2 == 0)
            nextMatch.Player1 = winner;
        else
            nextMatch.Player2 = winner;
        TryAutoResolve(rounds, fromRound + 1, fromMatch / 2);
    }

    private static void TryAutoResolve(List<List<BracketMatch>> rounds, int roundIdx, int matchIdx)
    {
        var m = rounds[roundIdx][matchIdx];
        if (m.IsResolved || string.IsNullOrEmpty(m.Player1) || string.IsNullOrEmpty(m.Player2)) return;
        var p1Bye = DeathrollGameIds.IsBye(m.Player1);
        var p2Bye = DeathrollGameIds.IsBye(m.Player2);
        if (!p1Bye && !p2Bye) return;
        m.Winner     = p1Bye ? m.Player2 : m.Player1;
        m.IsResolved = true;
        AdvanceWinner(rounds, roundIdx, matchIdx, m.Winner);
    }

    private static void PositionToNextActiveMatch(DeathrollTournamentState state)
    {
        state.IsThirdPlaceMatchActive = IsThirdPlaceMatchNext(state);
        if (state.IsThirdPlaceMatchActive) return;
        var next = FindNextActiveMatch(state);
        if (next == null) return;
        state.CurrentRoundIndex = next.Value.r;
        state.CurrentMatchIndex = next.Value.m;
    }

    private static bool IsThirdPlaceMatchNext(DeathrollTournamentState state)
    {
        var match = state.ThirdPlaceMatch;
        if (match == null || match.IsResolved) return false;
        return !string.IsNullOrEmpty(match.Player1) && !string.IsNullOrEmpty(match.Player2);
    }

    private static BracketMatch? FindNextMatch(DeathrollTournamentState state)
    {
        if (IsThirdPlaceMatchNext(state)) return state.ThirdPlaceMatch;
        var next = FindNextActiveMatch(state);
        if (next == null) return null;
        return state.Rounds[next.Value.r][next.Value.m];
    }

    private static (int r, int m)? FindNextActiveMatch(DeathrollTournamentState state)
    {
        for (var r = 0; r < state.Rounds.Count; r++)
        {
            for (var m = 0; m < state.Rounds[r].Count; m++)
            {
                var match = state.Rounds[r][m];
                if (match.IsResolved) continue;
                if (string.IsNullOrEmpty(match.Player1) || string.IsNullOrEmpty(match.Player2)) continue;
                return (r, m);
            }
        }
        return null;
    }

    private static List<List<BracketMatch>> GenerateBracket(List<string> players, bool spreadByes)
    {
        var size   = BracketMath.NextPowerOf2(players.Count);
        var padded = spreadByes ? PadWithSpreadByes(players, size) : PadWithTrailingByes(players, size);
        var rounds  = new List<List<BracketMatch>>();
        var firstRound = new List<BracketMatch>();
        for (var i = 0; i < size; i += 2)
        {
            var match = new BracketMatch { Player1 = padded[i], Player2 = padded[i + 1] };
            AutoResolveIfBye(match);
            firstRound.Add(match);
        }
        rounds.Add(firstRound);
        var slots = firstRound.Count / 2;
        while (slots >= 1)
        {
            var r = new List<BracketMatch>(slots);
            for (var i = 0; i < slots; i++) r.Add(new BracketMatch());
            rounds.Add(r);
            slots /= 2;
        }
        PropagateInitialByes(rounds);
        return rounds;
    }

    private static List<string> PadWithTrailingByes(List<string> players, int size)
    {
        var padded = players.ToList();
        while (padded.Count < size) padded.Add(DeathrollGameIds.ByeSlot);
        return padded;
    }

    private static List<string> PadWithSpreadByes(List<string> players, int size)
    {
        var matchCount = size / 2;
        var byeMatches = BracketMath.SpreadByeMatches(matchCount, size - players.Count);
        var padded     = new List<string>(size);
        var nextPlayer = 0;
        for (var matchIdx = 0; matchIdx < matchCount; matchIdx++)
        {
            padded.Add(players[nextPlayer]);
            nextPlayer++;
            if (byeMatches.Contains(matchIdx))
            {
                padded.Add(DeathrollGameIds.ByeSlot);
                continue;
            }
            padded.Add(players[nextPlayer]);
            nextPlayer++;
        }
        return padded;
    }

    private static void AutoResolveIfBye(BracketMatch match)
    {
        var p1Bye = DeathrollGameIds.IsBye(match.Player1);
        var p2Bye = DeathrollGameIds.IsBye(match.Player2);
        if (!p1Bye && !p2Bye) return;
        match.Winner     = p1Bye ? match.Player2 : match.Player1;
        match.IsResolved = true;
    }

    private static void PropagateInitialByes(List<List<BracketMatch>> rounds)
    {
        for (var r = 0; r < rounds.Count - 1; r++)
            for (var m = 0; m < rounds[r].Count; m++)
            {
                var match = rounds[r][m];
                if (!match.IsResolved || string.IsNullOrEmpty(match.Winner)) continue;
                AdvanceWinner(rounds, r, m, match.Winner);
            }
    }

    private static void ResetActiveMatchState(DeathrollTournamentState state)
    {
        state.OrderRollPlayer1       = 0;
        state.OrderRollPlayer2       = 0;
        state.LastOrderTiedValue     = 0;
        state.CurrentTurnPlayerName  = string.Empty;
        state.CurrentDeathrollMax    = 0;
        state.ActiveRollLog          = new();
        state.ActiveMatchPlayer1Wins = 0;
        state.ActiveMatchPlayer2Wins = 0;
        state.ActiveMatchPhase       = MatchPhase.NotStarted;
    }

    internal static bool NamesMatch(string a, string b)
    {
        var parsedA = PlayerInfoService.StripWorld(a);
        var parsedB = PlayerInfoService.StripWorld(b);
        if (parsedA.Equals(parsedB, StringComparison.OrdinalIgnoreCase)) return true;
        return CrossWorldNamesMatch(parsedA, parsedB) || CrossWorldNamesMatch(parsedB, parsedA);
    }

    private static bool CrossWorldNamesMatch(string fromChat, string registered)
    {
        var chatParts = fromChat.Split(' ');
        var regParts  = registered.Split(' ');
        if (chatParts.Length != 2 || regParts.Length != 2) return false;
        if (!chatParts[0].Equals(regParts[0], StringComparison.OrdinalIgnoreCase)) return false;
        return chatParts[1].StartsWith(regParts[1], StringComparison.OrdinalIgnoreCase)
            && chatParts[1].Length > regParts[1].Length
            && char.IsUpper(chatParts[1][regParts[1].Length]);
    }

    private void Save() => this.config.Save();
}
