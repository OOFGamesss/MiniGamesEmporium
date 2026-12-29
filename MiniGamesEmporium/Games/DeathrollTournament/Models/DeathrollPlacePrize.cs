using System;

namespace MiniGamesEmporium.Games.DeathrollTournament.Models;

[Serializable]
public sealed record DeathrollPlacePrize
{
    public const int MaxCustomTextLength = 64;
    public const int MaxItemQuantity     = 9_999;

    public DeathrollPrizeType Type { get; init; } = DeathrollPrizeType.Gil;
    public int Percent { get; init; } = 0;
    public uint ItemId { get; init; } = 0;
    public string ItemName { get; init; } = string.Empty;
    public int ItemQuantity { get; init; } = 1;
    public string CustomText { get; init; } = string.Empty;

    public static DeathrollPlacePrize GilShare(int percent) => new() { Type = DeathrollPrizeType.Gil, Percent = percent };

    public static DeathrollPlacePrize Nothing() => new() { Type = DeathrollPrizeType.None };

    public bool WinsGil() => Type == DeathrollPrizeType.Gil && Percent > 0;

    public bool IsItemOrCustom() => Type == DeathrollPrizeType.Item || Type == DeathrollPrizeType.Custom;

    public string ItemOrCustomLabel()
    {
        if (Type == DeathrollPrizeType.Custom) return CustomText.Trim();
        if (Type != DeathrollPrizeType.Item) return string.Empty;

        var itemName = ItemName.Trim();
        if (itemName.Length == 0) return string.Empty;
        if (ItemQuantity <= 1) return itemName;
        return $"{ItemQuantity:N0}x {itemName}";
    }

    public string Describe() => WinsGil() ? $"{Percent}% of the pot" : ItemOrCustomLabel();

    public static DeathrollPlacePrize CleanImported(DeathrollPlacePrize? imported)
    {
        if (imported == null) return Nothing();
        if (!Enum.IsDefined(imported.Type)) return Nothing();

        var customText = imported.CustomText ?? string.Empty;
        if (customText.Length > MaxCustomTextLength) customText = customText[..MaxCustomTextLength];
        return imported with
        {
            Percent      = Math.Clamp(imported.Percent, 0, 100),
            ItemName     = imported.ItemName ?? string.Empty,
            ItemQuantity = Math.Clamp(imported.ItemQuantity, 1, MaxItemQuantity),
            CustomText   = customText,
        };
    }
}
