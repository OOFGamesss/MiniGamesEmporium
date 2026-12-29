using MiniGamesEmporium.Config;
using MiniGamesEmporium.Games.DeathrollTournament.Services;
using MiniGamesEmporium.Services;

/// <summary>Sends the configurable tournament winner announcement message to chat, substituting the winning player name and final pot.</summary>

namespace MiniGamesEmporium.Games.DeathrollTournament.Actions;
public static class AnnounceTournamentWinner
{
    public static void Execute(string winner, PluginConfiguration config, ChatQueueService chatQueue)
    {
        var chat        = config.DeathrollTournament.Chat;
        var hasPodium   = config.DeathrollTournamentSession?.ThirdPlaceEnabledAtStart ?? false;
        var template    = hasPodium ? chat.AnnouncePodiumMessage : chat.AnnounceTournamentWinnerMessage;
        var winnerPrize = DeathrollTournamentService.GetPlacePrizeLabel(config, 1);
        var msg = DeathrollMessageFormatter.Format(
            template,
            config,
            winner: winner,
            prizeOverride: winnerPrize);
        chatQueue.Enqueue(msg);
    }
}
