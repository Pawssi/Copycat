using Dalamud.Bindings.ImGui;
using Dalamud.Game.Command;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;

namespace Copycat;

public sealed unsafe class Plugin : IDalamudPlugin
{
    private const string CommandName = "/copycat";

    [PluginService] private static IDalamudPluginInterface PluginInterface { get; set; } = null!;
    [PluginService] private static ICommandManager Commands { get; set; } = null!;

    private ExportedPortraitData? copied;
    private string status = "";
    private bool open;
    private bool withExpression = true;
    private bool withGaze = true;
    private bool withCamera;
    private bool withLighting;

    public Plugin()
    {
        Commands.AddHandler(CommandName, new CommandInfo((_, _) => Toggle()) { HelpMessage = "Open Copycat" });
        PluginInterface.UiBuilder.Draw += Draw;
        PluginInterface.UiBuilder.OpenMainUi += Toggle;
        PluginInterface.UiBuilder.OpenConfigUi += Toggle;
    }

    public void Dispose()
    {
        PluginInterface.UiBuilder.Draw -= Draw;
        PluginInterface.UiBuilder.OpenMainUi -= Toggle;
        PluginInterface.UiBuilder.OpenConfigUi -= Toggle;
        Commands.RemoveHandler(CommandName);
    }

    private void Toggle() => open = !open;

    private void Draw()
    {
        if (!open) return;
        if (ImGui.Begin("Copycat", ref open, ImGuiWindowFlags.AlwaysAutoResize))
        {
            if (ImGui.Button("Copy from open plate")) Copy();
            ImGui.Checkbox("Expression", ref withExpression);
            ImGui.Checkbox("Head and eye direction", ref withGaze);
            ImGui.Checkbox("Camera", ref withCamera);
            ImGui.Checkbox("Lighting", ref withLighting);
            ImGui.BeginDisabled(copied == null);
            if (ImGui.Button("Paste into portrait editor")) Paste();
            ImGui.EndDisabled();
            ImGui.TextUnformatted(status);
        }
        ImGui.End();
    }

    private void Copy()
    {
        var agent = AgentCharaCard.Instance();
        if (!agent->IsAgentActive() || agent->Data == null || agent->Data->IsNotCreated)
        {
            status = "Open a player's Adventurer Plate first.";
            return;
        }

        copied = agent->Data->PortraitData;
        status = $"Copied from {agent->Data->Name.ToString()}.";
    }

    private void Paste()
    {
        if (copied is not { } source) return;

        var agent = AgentBannerEditor.Instance();
        var state = agent->IsAgentActive() ? agent->EditorState : null;
        if (state == null || state->CharaView == null || !state->CharaView->CharaViewPortraitCharacterLoaded)
        {
            status = "Open your portrait editor and wait for your character to load.";
            return;
        }

        // Start from your current portrait and overwrite only the chosen parts.
        ExportedPortraitData data = default;
        state->CharaView->ExportPortraitData(&data);
        var skipped = "";

        if (IsUnlocked(state->Poses, source.BannerTimeline))
        {
            data.BannerTimeline = source.BannerTimeline;
            data.AnimationProgress = source.AnimationProgress;
        }
        else skipped += " Pose is locked or for another job.";

        if (withExpression)
        {
            if (source.Expression == 0 || IsUnlocked(state->Expressions, source.Expression))
                data.Expression = source.Expression;
            else skipped += " Expression is locked.";
        }

        if (withGaze)
        {
            data.HeadDirection = source.HeadDirection;
            data.EyeDirection = source.EyeDirection;
        }

        if (withCamera)
        {
            data.CameraPosition = source.CameraPosition;
            data.CameraTarget = source.CameraTarget;
            data.CameraZoom = source.CameraZoom;
            data.ImageRotation = source.ImageRotation;
        }

        if (withLighting)
        {
            data.DirectionalLightingColorRed = source.DirectionalLightingColorRed;
            data.DirectionalLightingColorGreen = source.DirectionalLightingColorGreen;
            data.DirectionalLightingColorBlue = source.DirectionalLightingColorBlue;
            data.DirectionalLightingBrightness = source.DirectionalLightingBrightness;
            data.DirectionalLightingVerticalAngle = source.DirectionalLightingVerticalAngle;
            data.DirectionalLightingHorizontalAngle = source.DirectionalLightingHorizontalAngle;
            data.AmbientLightingColorRed = source.AmbientLightingColorRed;
            data.AmbientLightingColorGreen = source.AmbientLightingColorGreen;
            data.AmbientLightingColorBlue = source.AmbientLightingColorBlue;
            data.AmbientLightingBrightness = source.AmbientLightingBrightness;
        }

        state->CharaView->ImportPortraitData(&data);
        state->SetHasChanged(true);
        status = "Pasted. Check the preview, then save." + skipped;
    }

    private static bool IsUnlocked(AgentBannerEditorState.Dataset set, ushort rowId)
    {
        for (var i = 0; i < set.UnlockedEntriesCount; i++)
            if (set.UnlockedEntries[i]->RowId == rowId)
                return true;
        return false;
    }
}
