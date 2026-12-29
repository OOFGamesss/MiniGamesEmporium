using MiniGamesEmporium.Config;
using MiniGamesEmporium.Games.Bar777.Config;
using MiniGamesEmporium.Games.CoinCollector.Config;
using MiniGamesEmporium.Games.DeathrollTournament.Config;
using MiniGamesEmporium.Games.DeathrollTournament.Models;
using MiniGamesEmporium.Games.HigherLower.Config;
using MiniGamesEmporium.Games.Raffle.Config;
using MiniGamesEmporium.Games.VotingMadness.Config;
using MiniGamesEmporium.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;

/// <summary>Creates, applies, and manages named plugin presets.</summary>

namespace MiniGamesEmporium.Services;
public sealed class PresetService
{
    private readonly PluginConfiguration config;

    private const int MaxBestOfRounds = 10;

    public PresetService(PluginConfiguration config)
    {
        this.config = config;
        EnsureDefaultPreset();
        SanitiseBestOfRounds();
    }

    private void SanitiseBestOfRounds()
    {
        var changed = false;
        changed |= TrimBestOfList(this.config.DeathrollTournament.BestOfPerRound);
        foreach (var preset in this.config.Presets)
            changed |= TrimBestOfList(preset.DeathrollTournament.BestOfPerRound);
        if (changed) this.config.Save();
    }

    private static bool TrimBestOfList(List<int> list)
    {
        if (list.Count <= MaxBestOfRounds) return false;
        list.RemoveRange(MaxBestOfRounds, list.Count - MaxBestOfRounds);
        return true;
    }

    private void EnsureDefaultPreset()
    {
        if (this.config.Presets.Count > 0) return;
        this.config.Presets.Add(new PluginPreset { Name = "Default" });
        this.config.ActivePresetIndex = 0;
        this.config.Save();
    }

    public void CreatePreset(string name)
    {
        this.config.Presets.Add(CaptureCurrentSettings(name));
        this.config.ActivePresetIndex = this.config.Presets.Count - 1;
        this.config.Save();
    }

    public void ApplyPreset(int index)
    {
        if (index < 0 || index >= this.config.Presets.Count) return;
        var preset = this.config.Presets[index];
        ApplyBar777Settings(preset.Bar777);
        ApplyDeathrollSettings(preset.DeathrollTournament);
        ApplyRaffleSettings(preset.Raffle);
        ApplyHigherLowerSettings(preset.HigherLower);
        ApplyVotingMadnessSettings(preset.VotingMadness);
        ApplyCoinCollectorSettings(preset.CoinCollector);
        this.config.QueueKeyword = preset.QueueKeyword;
        this.config.QueueJoinChannels = DeepClone(preset.QueueJoinChannels);
        this.config.ActivePresetIndex = index;
        this.config.Save();
    }

    public void UpdatePreset(int index)
    {
        if (index < 0 || index >= this.config.Presets.Count) return;
        var existing = this.config.Presets[index];
        var updated = CaptureCurrentSettings(existing.Name);
        updated.Id = existing.Id;
        this.config.Presets[index] = updated;
        this.config.Save();
    }

    public void DeletePreset(int index)
    {
        if (this.config.Presets.Count <= 1) return;
        this.config.Presets.RemoveAt(index);
        if (this.config.ActivePresetIndex >= this.config.Presets.Count)
            this.config.ActivePresetIndex = this.config.Presets.Count - 1;
        this.config.Save();
    }

    public void RenamePreset(int index, string newName)
    {
        if (index < 0 || index >= this.config.Presets.Count) return;
        if (string.IsNullOrWhiteSpace(newName)) return;
        this.config.Presets[index].Name = newName;
        this.config.Save();
    }

    private PluginPreset CaptureCurrentSettings(string name) => new()
    {
        Name = name,
        QueueKeyword = this.config.QueueKeyword,
        QueueJoinChannels = DeepClone(this.config.QueueJoinChannels),
        Bar777 = CaptureBar777(),
        DeathrollTournament = CaptureDeathroll(),
        Raffle = CaptureRaffle(),
        HigherLower = CaptureHigherLower(),
        VotingMadness = CaptureVotingMadness(),
        CoinCollector = CaptureCoinCollector(),
    };

    private Bar777Config CaptureBar777()
    {
        var s = this.config.Bar777;
        return new Bar777Config
        {
            CustomName         = s.CustomName,
            CostPerRoll        = s.CostPerRoll,
            MaxRolls           = s.MaxRolls,
            WinNumber          = s.WinNumber,
            BoostedPot         = s.BoostedPot,
            TradesToPotPercent = s.TradesToPotPercent,
            UseQueue           = s.UseQueue,
            AutoCatchRoll      = s.AutoCatchRoll,
            Chat               = DeepClone(s.Chat),
        };
    }

    private DeathrollTournamentConfig CaptureDeathroll()
    {
        var s = this.config.DeathrollTournament;
        return new DeathrollTournamentConfig
        {
            EntryCost                 = s.EntryCost,
            BoostedPot                = s.BoostedPot,
            PrizeType                 = s.PrizeType,
            PrizeItemId               = s.PrizeItemId,
            PrizeItemName             = s.PrizeItemName,
            PrizeItemQuantity         = s.PrizeItemQuantity,
            PrizeCustomText           = s.PrizeCustomText,
            BestOfPerRound            = new List<int>(s.BestOfPerRound),
            ThirdPlaceMatchEnabled    = s.ThirdPlaceMatchEnabled,
            ThirdPlaceBestOf          = s.ThirdPlaceBestOf,
            PrizeSplitEnabled         = s.PrizeSplitEnabled,
            FirstPlacePercent         = s.FirstPlacePercent,
            SecondPlacePrize          = s.SecondPlacePrize,
            ThirdPlacePrize           = s.ThirdPlacePrize,
            AutoNextMatch             = s.AutoNextMatch,
            AutoNextMatchDelaySeconds = s.AutoNextMatchDelaySeconds,
            AutoCatchNextRound        = s.AutoCatchNextRound,
            AutoJoinKeyword           = s.AutoJoinKeyword,
            JoinKeyword               = s.JoinKeyword,
            JoinChannels              = DeepClone(s.JoinChannels),
            BettingEnabled            = s.BettingEnabled,
            BetUnit                   = s.BetUnit,
            AutoBetKeyword            = s.AutoBetKeyword,
            BetKeyword                = s.BetKeyword,
            BetChannels               = DeepClone(s.BetChannels),
            Chat                      = DeepClone(s.Chat),
            WebVenueName              = s.WebVenueName,
            WebVenueImageUrl          = s.WebVenueImageUrl,
            WebhookUsername           = s.WebhookUsername,
            WebhookAvatarUrl          = s.WebhookAvatarUrl,
            DiscordWebhooks           = s.DiscordWebhooks.Select(e => new DeathrollTournamentDiscordEntry
            {
                Alias   = e.Alias,
                Url     = e.Url,
                Enabled = e.Enabled,
            }).ToList(),
        };
    }

    private RaffleConfig CaptureRaffle()
    {
        var s = this.config.Raffle;
        return new RaffleConfig
        {
            TicketCost           = s.TicketCost,
            MaxTicketsPerPlayer  = s.MaxTicketsPerPlayer,
            BoostedPot           = s.BoostedPot,
            TradesToPotPercent   = s.TradesToPotPercent,
            ShuffleTicketNumbers = s.ShuffleTicketNumbers,
            CloseHour            = s.CloseHour,
            CloseMinute          = s.CloseMinute,
            AutoJoinKeyword      = s.AutoJoinKeyword,
            JoinKeyword          = s.JoinKeyword,
            JoinChannels         = DeepClone(s.JoinChannels),
            Chat                 = DeepClone(s.Chat),
        };
    }

    private HigherLowerConfig CaptureHigherLower()
    {
        var s = this.config.HigherLower;
        return new HigherLowerConfig
        {
            EntryCost            = s.EntryCost,
            BoostedPot           = s.BoostedPot,
            DiceSides            = s.DiceSides,
            AutoWinCount         = s.AutoWinCount,
            TargetRounds         = s.TargetRounds,
            AllowMultipleWinners = s.AllowMultipleWinners,
            TradesToPotPercent   = s.TradesToPotPercent,
            Chat                 = DeepClone(s.Chat),
        };
    }

    private VotingMadnessConfig CaptureVotingMadness()
    {
        var s = this.config.VotingMadness;
        return new VotingMadnessConfig
        {
            Options            = new List<string>(s.Options),
            VoteChannels       = DeepClone(s.VoteChannels),
            MultipleChoice     = s.MultipleChoice,
            AllowMultipleVotes = s.AllowMultipleVotes,
            CloseHour          = s.CloseHour,
            CloseMinute        = s.CloseMinute,
            Chat               = DeepClone(s.Chat),
        };
    }

    private CoinCollectorConfig CaptureCoinCollector()
    {
        var s = this.config.CoinCollector;
        return new CoinCollectorConfig
        {
            EntryCost            = s.EntryCost,
            BoostedPot           = s.BoostedPot,
            StartingRollMax      = s.StartingRollMax,
            AutoWinCount         = s.AutoWinCount,
            TargetCoins          = s.TargetCoins,
            AllowMultipleWinners = s.AllowMultipleWinners,
            TradesToPotPercent   = s.TradesToPotPercent,
            Chat                  = DeepClone(s.Chat),
            TradeOnRequestGil     = s.TradeOnRequestGil,
            AutoBeginOnPayment    = s.AutoBeginOnPayment,
            AutoEndTurn           = s.AutoEndTurn,
            AutoEndTurnDelayMs    = s.AutoEndTurnDelayMs,
            AllowMultipleAttempts = s.AllowMultipleAttempts,
        };
    }

    private void ApplyBar777Settings(Bar777Config b)
    {
        this.config.Bar777.CustomName         = b.CustomName;
        this.config.Bar777.CostPerRoll        = b.CostPerRoll;
        this.config.Bar777.MaxRolls           = b.MaxRolls;
        this.config.Bar777.WinNumber          = b.WinNumber;
        this.config.Bar777.BoostedPot         = b.BoostedPot;
        this.config.Bar777.TradesToPotPercent = b.TradesToPotPercent;
        this.config.Bar777.UseQueue           = b.UseQueue;
        this.config.Bar777.AutoCatchRoll      = b.AutoCatchRoll;
        this.config.Bar777.Chat               = DeepClone(b.Chat);
    }

    private void ApplyDeathrollSettings(DeathrollTournamentConfig d)
    {
        this.config.DeathrollTournament.EntryCost                 = d.EntryCost;
        this.config.DeathrollTournament.BoostedPot                = d.BoostedPot;
        this.config.DeathrollTournament.PrizeType                 = d.PrizeType;
        this.config.DeathrollTournament.PrizeItemId               = d.PrizeItemId;
        this.config.DeathrollTournament.PrizeItemName             = d.PrizeItemName;
        this.config.DeathrollTournament.PrizeItemQuantity         = d.PrizeItemQuantity;
        this.config.DeathrollTournament.PrizeCustomText           = d.PrizeCustomText;
        this.config.DeathrollTournament.BestOfPerRound            = new List<int>(d.BestOfPerRound);
        this.config.DeathrollTournament.ThirdPlaceMatchEnabled    = d.ThirdPlaceMatchEnabled;
        this.config.DeathrollTournament.ThirdPlaceBestOf          = d.ThirdPlaceBestOf;
        this.config.DeathrollTournament.PrizeSplitEnabled         = d.PrizeSplitEnabled;
        this.config.DeathrollTournament.FirstPlacePercent         = d.FirstPlacePercent;
        this.config.DeathrollTournament.SecondPlacePrize          = d.SecondPlacePrize;
        this.config.DeathrollTournament.ThirdPlacePrize           = d.ThirdPlacePrize;
        this.config.DeathrollTournament.AutoNextMatch             = d.AutoNextMatch;
        this.config.DeathrollTournament.AutoNextMatchDelaySeconds = d.AutoNextMatchDelaySeconds;
        this.config.DeathrollTournament.AutoCatchNextRound        = d.AutoCatchNextRound;
        this.config.DeathrollTournament.AutoJoinKeyword           = d.AutoJoinKeyword;
        this.config.DeathrollTournament.JoinKeyword               = d.JoinKeyword;
        this.config.DeathrollTournament.JoinChannels              = DeepClone(d.JoinChannels);
        this.config.DeathrollTournament.BettingEnabled            = d.BettingEnabled;
        this.config.DeathrollTournament.BetUnit                   = d.BetUnit;
        this.config.DeathrollTournament.AutoBetKeyword            = d.AutoBetKeyword;
        this.config.DeathrollTournament.BetKeyword                = d.BetKeyword;
        this.config.DeathrollTournament.BetChannels               = DeepClone(d.BetChannels);
        this.config.DeathrollTournament.Chat                      = DeepClone(d.Chat);
        this.config.DeathrollTournament.WebVenueName              = d.WebVenueName;
        this.config.DeathrollTournament.WebVenueImageUrl          = d.WebVenueImageUrl;
        this.config.DeathrollTournament.WebhookUsername           = d.WebhookUsername;
        this.config.DeathrollTournament.WebhookAvatarUrl          = d.WebhookAvatarUrl;
        this.config.DeathrollTournament.DiscordWebhooks           = d.DiscordWebhooks.Select(e => new DeathrollTournamentDiscordEntry
        {
            Alias   = e.Alias,
            Url     = e.Url,
            Enabled = e.Enabled,
        }).ToList();
    }

    private void ApplyRaffleSettings(RaffleConfig r)
    {
        this.config.Raffle.TicketCost           = r.TicketCost;
        this.config.Raffle.MaxTicketsPerPlayer  = r.MaxTicketsPerPlayer;
        this.config.Raffle.BoostedPot           = r.BoostedPot;
        this.config.Raffle.TradesToPotPercent   = r.TradesToPotPercent;
        this.config.Raffle.ShuffleTicketNumbers = r.ShuffleTicketNumbers;
        this.config.Raffle.CloseHour            = r.CloseHour;
        this.config.Raffle.CloseMinute          = r.CloseMinute;
        this.config.Raffle.AutoJoinKeyword      = r.AutoJoinKeyword;
        this.config.Raffle.JoinKeyword          = r.JoinKeyword;
        this.config.Raffle.JoinChannels         = DeepClone(r.JoinChannels);
        this.config.Raffle.Chat                 = DeepClone(r.Chat);
    }

    private void ApplyHigherLowerSettings(HigherLowerConfig h)
    {
        this.config.HigherLower.EntryCost            = h.EntryCost;
        this.config.HigherLower.BoostedPot           = h.BoostedPot;
        this.config.HigherLower.DiceSides            = h.DiceSides;
        this.config.HigherLower.AutoWinCount         = h.AutoWinCount;
        this.config.HigherLower.TargetRounds         = h.TargetRounds;
        this.config.HigherLower.AllowMultipleWinners = h.AllowMultipleWinners;
        this.config.HigherLower.TradesToPotPercent   = h.TradesToPotPercent;
        this.config.HigherLower.Chat                 = DeepClone(h.Chat);
    }

    private void ApplyVotingMadnessSettings(VotingMadnessConfig v)
    {
        this.config.VotingMadness.Options            = new List<string>(v.Options);
        this.config.VotingMadness.VoteChannels       = DeepClone(v.VoteChannels);
        this.config.VotingMadness.MultipleChoice     = v.MultipleChoice;
        this.config.VotingMadness.AllowMultipleVotes = v.AllowMultipleVotes;
        this.config.VotingMadness.CloseHour          = v.CloseHour;
        this.config.VotingMadness.CloseMinute        = v.CloseMinute;
        this.config.VotingMadness.Chat               = DeepClone(v.Chat);
    }

    private void ApplyCoinCollectorSettings(CoinCollectorConfig c)
    {
        this.config.CoinCollector.EntryCost            = c.EntryCost;
        this.config.CoinCollector.BoostedPot           = c.BoostedPot;
        this.config.CoinCollector.StartingRollMax      = c.StartingRollMax;
        this.config.CoinCollector.AutoWinCount         = c.AutoWinCount;
        this.config.CoinCollector.TargetCoins          = c.TargetCoins;
        this.config.CoinCollector.AllowMultipleWinners = c.AllowMultipleWinners;
        this.config.CoinCollector.TradesToPotPercent   = c.TradesToPotPercent;
        this.config.CoinCollector.Chat                  = DeepClone(c.Chat);
        this.config.CoinCollector.TradeOnRequestGil     = c.TradeOnRequestGil;
        this.config.CoinCollector.AutoBeginOnPayment    = c.AutoBeginOnPayment;
        this.config.CoinCollector.AutoEndTurn           = c.AutoEndTurn;
        this.config.CoinCollector.AutoEndTurnDelayMs    = c.AutoEndTurnDelayMs;
        this.config.CoinCollector.AllowMultipleAttempts = c.AllowMultipleAttempts;
    }

    public string BuildExportString(bool bar777, bool deathroll, bool raffle, bool higherlower, bool votingMadness, bool coinCollector, bool discord, bool queue)
    {
        var payload = new PresetExportPayload
        {
            Bar777              = bar777        ? CaptureBar777Export()         : null,
            DeathrollTournament = deathroll     ? CaptureDeathrollExport()      : null,
            Raffle              = raffle        ? CaptureRaffleExport()         : null,
            HigherLower         = higherlower   ? CaptureHigherLowerExport()    : null,
            VotingMadness       = votingMadness ? CaptureVotingMadnessExport()  : null,
            CoinCollector       = coinCollector ? CaptureCoinCollectorExport()  : null,
            Discord             = discord       ? CaptureDiscordExport()        : null,
            QueueKeyword        = queue         ? this.config.QueueKeyword      : null,
            QueueJoinChannels   = queue         ? DeepClone(this.config.QueueJoinChannels) : null,
        };
        var json = JsonSerializer.Serialize(payload);
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
    }

    public int GetDefaultFallbackIndex() =>
        this.config.Presets.FindIndex(p => string.Equals(p.Name, "Default", StringComparison.OrdinalIgnoreCase));

    public bool TryParseExportString(string base64, out PresetExportPayload? payload)
    {
        try
        {
            var json = Encoding.UTF8.GetString(Convert.FromBase64String(base64.Trim()));
            payload  = JsonSerializer.Deserialize<PresetExportPayload>(json);
            return payload != null;
        }
        catch
        {
            payload = null;
            return false;
        }
    }

    public bool TryImportPreset(string name, string base64, int? fallbackIndex, out string? error)
    {
        try
        {
            var json    = Encoding.UTF8.GetString(Convert.FromBase64String(base64.Trim()));
            var payload = JsonSerializer.Deserialize<PresetExportPayload>(json);
            if (payload == null) { error = "Invalid preset string."; return false; }
            var def = fallbackIndex.HasValue && fallbackIndex.Value >= 0 && fallbackIndex.Value < this.config.Presets.Count
                ? this.config.Presets[fallbackIndex.Value]
                : null;
            var preset = BuildPresetFromPayload(name, payload, def);
            this.config.Presets.Add(preset);
            this.config.ActivePresetIndex = this.config.Presets.Count - 1;
            ApplyPreset(this.config.ActivePresetIndex);
            error = null;
            return true;
        }
        catch (Exception)
        {
            error = "Could not decode the preset string. Please verify it is valid.";
            return false;
        }
    }

    private PluginPreset BuildPresetFromPayload(string name, PresetExportPayload payload, PluginPreset? def) => new()
    {
        Name                = name,
        Bar777              = BuildBar777FromPayload(payload.Bar777, def),
        DeathrollTournament = BuildDeathrollFromPayload(payload.DeathrollTournament, payload.Discord, def),
        Raffle              = BuildRaffleFromPayload(payload.Raffle, def),
        HigherLower         = BuildHigherLowerFromPayload(payload.HigherLower, def),
        VotingMadness       = BuildVotingMadnessFromPayload(payload.VotingMadness, def),
        CoinCollector       = BuildCoinCollectorFromPayload(payload.CoinCollector, def),
        QueueKeyword        = payload.QueueKeyword        ?? def?.QueueKeyword        ?? "!join",
        QueueJoinChannels   = payload.QueueJoinChannels  != null
            ? DeepClone(payload.QueueJoinChannels)
            : (def != null ? DeepClone(def.QueueJoinChannels) : new QueueConfig()),
    };

    private static Bar777Config BuildBar777FromPayload(Bar777ExportEntry? entry, PluginPreset? def)
    {
        if (entry == null)
            return def != null ? DeepClone(def.Bar777) : new Bar777Config();
        return new Bar777Config
        {
            CustomName         = entry.CustomName,
            CostPerRoll        = entry.CostPerRoll,
            MaxRolls           = entry.MaxRolls,
            WinNumber          = entry.WinNumber,
            BoostedPot         = entry.BoostedPot,
            TradesToPotPercent = entry.TradesToPotPercent,
            UseQueue           = entry.UseQueue,
            AutoCatchRoll      = entry.AutoCatchRoll,
            Chat               = DeepClone(entry.Chat),
        };
    }

    private static DeathrollTournamentConfig BuildDeathrollFromPayload(
        DeathrollExportEntry? entry, DiscordExportEntry? discordEntry, PluginPreset? def)
    {
        var (webhooks, username, avatarUrl) = ResolveDiscord(discordEntry, def);
        if (entry == null)
        {
            var source = def != null ? DeepClone(def.DeathrollTournament) : new DeathrollTournamentConfig();
            source.DiscordWebhooks  = webhooks;
            source.WebhookUsername  = username;
            source.WebhookAvatarUrl = avatarUrl;
            return source;
        }
        return new DeathrollTournamentConfig
        {
            EntryCost                 = entry.EntryCost,
            BoostedPot                = entry.BoostedPot,
            PrizeType                 = entry.PrizeType,
            PrizeItemId               = entry.PrizeItemId,
            PrizeItemName             = entry.PrizeItemName,
            PrizeItemQuantity         = Math.Clamp(entry.PrizeItemQuantity, 1, DeathrollPlacePrize.MaxItemQuantity),
            PrizeCustomText           = entry.PrizeCustomText,
            BestOfPerRound            = new List<int>(entry.BestOfPerRound),
            ThirdPlaceMatchEnabled    = entry.ThirdPlaceMatchEnabled,
            ThirdPlaceBestOf          = entry.ThirdPlaceBestOf,
            PrizeSplitEnabled         = entry.PrizeSplitEnabled,
            FirstPlacePercent         = Math.Clamp(entry.FirstPlacePercent, 0, 100),
            SecondPlacePrize          = DeathrollPlacePrize.CleanImported(entry.SecondPlacePrize),
            ThirdPlacePrize           = DeathrollPlacePrize.CleanImported(entry.ThirdPlacePrize),
            AutoNextMatch             = entry.AutoNextMatch,
            AutoNextMatchDelaySeconds = entry.AutoNextMatchDelaySeconds,
            AutoCatchNextRound        = entry.AutoCatchNextRound,
            AutoJoinKeyword           = entry.AutoJoinKeyword,
            JoinKeyword               = entry.JoinKeyword,
            JoinChannels              = DeepClone(entry.JoinChannels),
            BettingEnabled            = entry.BettingEnabled,
            BetUnit                   = entry.BetUnit,
            AutoBetKeyword            = entry.AutoBetKeyword,
            BetKeyword                = entry.BetKeyword,
            BetChannels               = DeepClone(entry.BetChannels),
            Chat                      = DeepClone(entry.Chat),
            WebVenueName              = entry.WebVenueName,
            WebVenueImageUrl          = entry.WebVenueImageUrl,
            WebhookUsername           = username,
            WebhookAvatarUrl          = avatarUrl,
            DiscordWebhooks           = webhooks,
        };
    }

    private static (List<DeathrollTournamentDiscordEntry> Webhooks, string Username, string AvatarUrl) ResolveDiscord(
        DiscordExportEntry? entry, PluginPreset? def)
    {
        if (entry != null)
            return (
                entry.Webhooks.Select(w => new DeathrollTournamentDiscordEntry
                {
                    Alias   = w.Alias,
                    Url     = w.Url,
                    Enabled = w.Enabled,
                }).ToList(),
                entry.WebhookUsername,
                entry.WebhookAvatarUrl
            );
        if (def != null)
            return (
                def.DeathrollTournament.DiscordWebhooks.Select(e => new DeathrollTournamentDiscordEntry
                {
                    Alias   = e.Alias,
                    Url     = e.Url,
                    Enabled = e.Enabled,
                }).ToList(),
                def.DeathrollTournament.WebhookUsername,
                def.DeathrollTournament.WebhookAvatarUrl
            );
        return (new List<DeathrollTournamentDiscordEntry>(), "Deathroll Tournament",
            "https://raw.githubusercontent.com/OOFGamesss/OOFGamesPlugins/main/images/deathrolltournament.png");
    }

    private static RaffleConfig BuildRaffleFromPayload(RaffleExportEntry? entry, PluginPreset? def)
    {
        if (entry == null)
            return def != null ? DeepClone(def.Raffle) : new RaffleConfig();
        return new RaffleConfig
        {
            TicketCost           = entry.TicketCost,
            MaxTicketsPerPlayer  = entry.MaxTicketsPerPlayer,
            BoostedPot           = entry.BoostedPot,
            TradesToPotPercent   = entry.TradesToPotPercent,
            ShuffleTicketNumbers = entry.ShuffleTicketNumbers,
            CloseHour            = entry.CloseHour,
            CloseMinute          = entry.CloseMinute,
            AutoJoinKeyword      = entry.AutoJoinKeyword,
            JoinKeyword          = entry.JoinKeyword,
            JoinChannels         = DeepClone(entry.JoinChannels),
            Chat                 = DeepClone(entry.Chat),
        };
    }

    private static HigherLowerConfig BuildHigherLowerFromPayload(HigherLowerExportEntry? entry, PluginPreset? def)
    {
        if (entry == null)
            return def != null ? DeepClone(def.HigherLower) : new HigherLowerConfig();
        return new HigherLowerConfig
        {
            EntryCost            = entry.EntryCost,
            BoostedPot           = entry.BoostedPot,
            DiceSides            = entry.DiceSides,
            AutoWinCount         = entry.AutoWinCount,
            TargetRounds         = entry.TargetRounds,
            AllowMultipleWinners = entry.AllowMultipleWinners,
            TradesToPotPercent   = entry.TradesToPotPercent,
            Chat                 = DeepClone(entry.Chat),
        };
    }

    private static VotingMadnessConfig BuildVotingMadnessFromPayload(VotingMadnessExportEntry? entry, PluginPreset? def)
    {
        if (entry == null)
            return def != null ? DeepClone(def.VotingMadness) : new VotingMadnessConfig();
        return new VotingMadnessConfig
        {
            Options            = new List<string>(entry.Options),
            VoteChannels       = DeepClone(entry.VoteChannels),
            MultipleChoice     = entry.MultipleChoice,
            AllowMultipleVotes = entry.AllowMultipleVotes,
            CloseHour          = entry.CloseHour,
            CloseMinute        = entry.CloseMinute,
            Chat               = DeepClone(entry.Chat),
        };
    }

    private static CoinCollectorConfig BuildCoinCollectorFromPayload(CoinCollectorExportEntry? entry, PluginPreset? def)
    {
        if (entry == null)
            return def != null ? DeepClone(def.CoinCollector) : new CoinCollectorConfig();
        return new CoinCollectorConfig
        {
            EntryCost            = entry.EntryCost,
            BoostedPot           = entry.BoostedPot,
            StartingRollMax      = entry.StartingRollMax,
            AutoWinCount         = entry.AutoWinCount,
            TargetCoins          = entry.TargetCoins,
            AllowMultipleWinners = entry.AllowMultipleWinners,
            TradesToPotPercent   = entry.TradesToPotPercent,
            Chat                  = DeepClone(entry.Chat),
            TradeOnRequestGil     = entry.TradeOnRequestGil,
            AutoBeginOnPayment    = entry.AutoBeginOnPayment,
            AutoEndTurn           = entry.AutoEndTurn,
            AutoEndTurnDelayMs    = entry.AutoEndTurnDelayMs,
            AllowMultipleAttempts = entry.AllowMultipleAttempts,
        };
    }

    private Bar777ExportEntry CaptureBar777Export()
    {
        var s = this.config.Bar777;
        return new Bar777ExportEntry
        {
            CustomName         = s.CustomName,
            CostPerRoll        = s.CostPerRoll,
            MaxRolls           = s.MaxRolls,
            WinNumber          = s.WinNumber,
            BoostedPot         = s.BoostedPot,
            TradesToPotPercent = s.TradesToPotPercent,
            UseQueue           = s.UseQueue,
            AutoCatchRoll      = s.AutoCatchRoll,
            Chat               = DeepClone(s.Chat),
        };
    }

    private DeathrollExportEntry CaptureDeathrollExport()
    {
        var s = this.config.DeathrollTournament;
        return new DeathrollExportEntry
        {
            EntryCost                 = s.EntryCost,
            BoostedPot                = s.BoostedPot,
            PrizeType                 = s.PrizeType,
            PrizeItemId               = s.PrizeItemId,
            PrizeItemName             = s.PrizeItemName,
            PrizeItemQuantity         = s.PrizeItemQuantity,
            PrizeCustomText           = s.PrizeCustomText,
            BestOfPerRound            = new List<int>(s.BestOfPerRound),
            ThirdPlaceMatchEnabled    = s.ThirdPlaceMatchEnabled,
            ThirdPlaceBestOf          = s.ThirdPlaceBestOf,
            PrizeSplitEnabled         = s.PrizeSplitEnabled,
            FirstPlacePercent         = s.FirstPlacePercent,
            SecondPlacePrize          = s.SecondPlacePrize,
            ThirdPlacePrize           = s.ThirdPlacePrize,
            AutoNextMatch             = s.AutoNextMatch,
            AutoNextMatchDelaySeconds = s.AutoNextMatchDelaySeconds,
            AutoCatchNextRound        = s.AutoCatchNextRound,
            AutoJoinKeyword           = s.AutoJoinKeyword,
            JoinKeyword               = s.JoinKeyword,
            JoinChannels              = DeepClone(s.JoinChannels),
            BettingEnabled            = s.BettingEnabled,
            BetUnit                   = s.BetUnit,
            AutoBetKeyword            = s.AutoBetKeyword,
            BetKeyword                = s.BetKeyword,
            BetChannels               = DeepClone(s.BetChannels),
            WebVenueName              = s.WebVenueName,
            WebVenueImageUrl          = s.WebVenueImageUrl,
            Chat                      = DeepClone(s.Chat),
        };
    }

    private RaffleExportEntry CaptureRaffleExport()
    {
        var s = this.config.Raffle;
        return new RaffleExportEntry
        {
            TicketCost           = s.TicketCost,
            MaxTicketsPerPlayer  = s.MaxTicketsPerPlayer,
            BoostedPot           = s.BoostedPot,
            TradesToPotPercent   = s.TradesToPotPercent,
            ShuffleTicketNumbers = s.ShuffleTicketNumbers,
            CloseHour            = s.CloseHour,
            CloseMinute          = s.CloseMinute,
            AutoJoinKeyword      = s.AutoJoinKeyword,
            JoinKeyword          = s.JoinKeyword,
            JoinChannels         = DeepClone(s.JoinChannels),
            Chat                 = DeepClone(s.Chat),
        };
    }

    private HigherLowerExportEntry CaptureHigherLowerExport()
    {
        var s = this.config.HigherLower;
        return new HigherLowerExportEntry
        {
            EntryCost            = s.EntryCost,
            BoostedPot           = s.BoostedPot,
            DiceSides            = s.DiceSides,
            AutoWinCount         = s.AutoWinCount,
            TargetRounds         = s.TargetRounds,
            AllowMultipleWinners = s.AllowMultipleWinners,
            TradesToPotPercent   = s.TradesToPotPercent,
            Chat                 = DeepClone(s.Chat),
        };
    }

    private VotingMadnessExportEntry CaptureVotingMadnessExport()
    {
        var s = this.config.VotingMadness;
        return new VotingMadnessExportEntry
        {
            Options            = new List<string>(s.Options),
            VoteChannels       = DeepClone(s.VoteChannels),
            MultipleChoice     = s.MultipleChoice,
            AllowMultipleVotes = s.AllowMultipleVotes,
            CloseHour          = s.CloseHour,
            CloseMinute        = s.CloseMinute,
            Chat               = DeepClone(s.Chat),
        };
    }

    private CoinCollectorExportEntry CaptureCoinCollectorExport()
    {
        var s = this.config.CoinCollector;
        return new CoinCollectorExportEntry
        {
            EntryCost            = s.EntryCost,
            BoostedPot           = s.BoostedPot,
            StartingRollMax      = s.StartingRollMax,
            AutoWinCount         = s.AutoWinCount,
            TargetCoins          = s.TargetCoins,
            AllowMultipleWinners = s.AllowMultipleWinners,
            TradesToPotPercent   = s.TradesToPotPercent,
            Chat                  = DeepClone(s.Chat),
            TradeOnRequestGil     = s.TradeOnRequestGil,
            AutoBeginOnPayment    = s.AutoBeginOnPayment,
            AutoEndTurn           = s.AutoEndTurn,
            AutoEndTurnDelayMs    = s.AutoEndTurnDelayMs,
            AllowMultipleAttempts = s.AllowMultipleAttempts,
        };
    }

    private DiscordExportEntry CaptureDiscordExport() => new()
    {
        Webhooks = this.config.DeathrollTournament.DiscordWebhooks.Select(e => new DiscordWebhookExportItem
        {
            Alias   = e.Alias,
            Url     = e.Url,
            Enabled = e.Enabled,
        }).ToList(),
        WebhookUsername  = this.config.DeathrollTournament.WebhookUsername,
        WebhookAvatarUrl = this.config.DeathrollTournament.WebhookAvatarUrl,
    };

    private static T DeepClone<T>(T obj) where T : notnull
    {
        var json = JsonSerializer.Serialize(obj);
        return JsonSerializer.Deserialize<T>(json)!;
    }
}
