namespace MiniGamesEmporium.Games.DeathrollTournament.Models;

public sealed class DeathrollPodiumPlace
{
    public int Place { get; init; }
    public string PlayerName { get; init; } = string.Empty;
    public DeathrollPrizeType PrizeType { get; init; } = DeathrollPrizeType.None;
    public string PrizeLabel { get; init; } = string.Empty;
    public long PrizeGil { get; init; }
    public long PaidGil { get; init; }
    public bool IsPrizeGiven { get; init; }

    public string Ordinal() => OrdinalFor(Place);

    public static string OrdinalFor(int place)
    {
        if (place == 1) return "1st";
        if (place == 2) return "2nd";
        return "3rd";
    }
}
