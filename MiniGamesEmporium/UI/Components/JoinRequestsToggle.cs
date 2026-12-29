using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace MiniGamesEmporium.UI.Components;
internal static class JoinRequestsToggle
{
    internal static bool Draw(bool isPaused, string id)
    {
        if (!isPaused)
            return DrawPauseButton(id);

        var clicked = DrawResumeButton(id);
        ImGui.SameLine();
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(EmporiumNeonTheme.WarnAmber, "Join requests are paused");
        return clicked;
    }

    private static bool DrawPauseButton(string id)
    {
        using var colours = UIHelper.PushOrangeButtonColours();
        var clicked = UIHelper.IconTextButton(FontAwesomeIcon.Pause, "Pause Join Requests", id);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Stops new players from joining. You can still add players yourself");
        return clicked;
    }

    private static bool DrawResumeButton(string id)
    {
        using var colours = UIHelper.PushGreenButtonColours();
        var clicked = UIHelper.IconTextButton(FontAwesomeIcon.Play, "Resume Join Requests", id);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Lets new players join again");
        return clicked;
    }
}
