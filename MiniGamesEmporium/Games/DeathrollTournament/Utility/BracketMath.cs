using System.Collections.Generic;

/// <summary>Pure bracket sizing maths for Deathroll Tournament seeding.</summary>

namespace MiniGamesEmporium.Games.DeathrollTournament.Utility;
public static class BracketMath
{
    public static int NextPowerOf2(int n)
    {
        if (n <= 1) return 2;
        var p = 1;
        while (p < n) p <<= 1;
        return p;
    }

    public static HashSet<int> SpreadByeMatches(int matchCount, int byeCount)
    {
        var byeMatches = new HashSet<int>();
        for (var i = 0; i < byeCount; i++)
        {
            var spreadIndex = ReverseBits(i, matchCount);
            byeMatches.Add(matchCount - 1 - spreadIndex);
        }
        return byeMatches;
    }

    private static int ReverseBits(int value, int powerOfTwo)
    {
        var reversed = 0;
        for (var bit = 1; bit < powerOfTwo; bit <<= 1)
        {
            reversed <<= 1;
            if ((value & bit) != 0) reversed |= 1;
        }
        return reversed;
    }
}
