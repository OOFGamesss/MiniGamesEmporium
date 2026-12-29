using System;
using System.Collections.Generic;
using System.Linq;
using MiniGamesEmporium.Games.DeathrollTournament.Models;

namespace MiniGamesEmporium.Games.DeathrollTournament.Utility;

public static class DeathrollPlacePrizes
{
    public const int PlaceCount = 3;

    public static bool AnyPlaceWinsGil(IReadOnlyList<DeathrollPlacePrize> prizes) => prizes.Any(prize => prize.WinsGil());

    public static bool IsGilOnly(IReadOnlyList<DeathrollPlacePrize> prizes) => !prizes.Any(prize => prize.IsItemOrCustom());

    public static bool HasGilPlace(IReadOnlyList<DeathrollPlacePrize> prizes) => prizes.Any(prize => prize.Type == DeathrollPrizeType.Gil);

    public static int TotalGilPercent(IReadOnlyList<DeathrollPlacePrize> prizes)
    {
        return prizes
            .Where(prize => prize.Type == DeathrollPrizeType.Gil)
            .Sum(prize => prize.Percent);
    }

    public static long GilShareFor(IReadOnlyList<DeathrollPlacePrize> prizes, int place, long pot)
    {
        if (!prizes[place - 1].WinsGil()) return 0L;

        var safePot        = Math.Max(0L, pot);
        var share          = safePot * prizes[place - 1].Percent / 100;
        var isWholePotPaid = TotalGilPercent(prizes) == 100;
        if (!isWholePotPaid || place != HighestGilPlace(prizes)) return share;

        var sharesOfAllPlaces = prizes
            .Where(prize => prize.WinsGil())
            .Sum(prize => safePot * prize.Percent / 100);
        var roundingLeftover = safePot - sharesOfAllPlaces;
        return share + roundingLeftover;
    }

    public static List<DeathrollPlacePrize> WithoutThirdPlace(IReadOnlyList<DeathrollPlacePrize> prizes)
    {
        var first = prizes[0];
        var third = prizes[2];
        if (first.Type == DeathrollPrizeType.Gil && third.Type == DeathrollPrizeType.Gil)
            first = first with { Percent = first.Percent + third.Percent };
        return [first, prizes[1], DeathrollPlacePrize.Nothing()];
    }

    public static string? FindProblem(IReadOnlyList<DeathrollPlacePrize> prizes)
    {
        for (var place = 1; place <= PlaceCount; place++)
        {
            var problem = FindPlaceProblem(prizes[place - 1], DeathrollPodiumPlace.OrdinalFor(place));
            if (problem != null) return problem;
        }
        return FindPercentProblem(prizes);
    }

    private static string? FindPlaceProblem(DeathrollPlacePrize prize, string ordinal)
    {
        var isBlank = prize.ItemOrCustomLabel().Length == 0;
        if (prize.Type == DeathrollPrizeType.Item && isBlank) return $"Choose an item for {ordinal} place.";
        if (prize.Type == DeathrollPrizeType.Custom && isBlank) return $"Enter a custom prize for {ordinal} place.";
        if (prize.Type == DeathrollPrizeType.Gil && prize.Percent <= 0) return $"Give {ordinal} place a share of the pot, or choose another prize type.";
        return null;
    }

    private static string? FindPercentProblem(IReadOnlyList<DeathrollPlacePrize> prizes)
    {
        var total = TotalGilPercent(prizes);
        if (total > 100) return $"The Gil shares add up to {total}%. They can't be more than 100%.";
        if (total < 100 && IsGilOnly(prizes)) return $"The Gil shares add up to {total}%. They must total 100%.";
        return null;
    }

    private static int HighestGilPlace(IReadOnlyList<DeathrollPlacePrize> prizes)
    {
        for (var place = 1; place <= PlaceCount; place++)
        {
            if (prizes[place - 1].WinsGil()) return place;
        }
        return 0;
    }
}
