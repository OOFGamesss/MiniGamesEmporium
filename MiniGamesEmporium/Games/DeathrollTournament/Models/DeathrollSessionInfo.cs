using System;
using System.Collections.Generic;

/// <summary>Entry cost and boosted pot locked in when a Deathroll Tournament session opens.</summary>

namespace MiniGamesEmporium.Games.DeathrollTournament.Models;
[Serializable]
public class DeathrollSessionInfo
{
    public long EntryCost { get; set; }
    public long BoostedPot { get; set; }
    public long PotAdjustment { get; set; } = 0L;
    public DeathrollPrizeType PrizeType { get; set; } = DeathrollPrizeType.Gil;
    public string PrizeItemName { get; set; } = string.Empty;
    public int PrizeItemQuantity { get; set; } = 1;
    public string PrizeCustomText { get; set; } = string.Empty;
    public bool ThirdPlaceMatchEnabled { get; set; }
    public List<DeathrollPlacePrize> PlacePrizes { get; set; } = new();
    public bool BettingEnabled { get; set; }
    public long BetUnit { get; set; }
    public bool JoinRequestsPaused { get; set; } = false;
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
}
