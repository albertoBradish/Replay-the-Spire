using Godot;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen;
using SpireReplay;
using SpireReplay.Playback;

namespace ReplayHarness;

internal static class HistoryUiAcceptance
{
    internal static async Task WatchAsync(NMainMenu menu, string evidence)
    {
        var tree = menu.GetTree();
        var root = tree.Root;
        string locale = LocManager.Instance.Language;
        async Task Shot(string name)
        {
            await tree.ToSignal(tree.CreateTimer(.35, true, false, true), SceneTreeTimer.SignalName.Timeout);
            await tree.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var img = root.GetTexture().GetImage();
            if (img.SavePng(Path.Combine(evidence, name + "-" + locale + ".png")) != Error.Ok)
                throw new IOException("Could not save native UI evidence");
        }
        static T Named<T>(Node n, string name) where T : Node => (T)n.FindChild(name, true, false);
        menu.SubmenuStack.PushSubmenuType<NCompendiumSubmenu>();
        var history = menu.SubmenuStack.PushSubmenuType<NRunHistory>();
        await JourneyAcceptance.Wait(() => history.FindChild("ReplayHistorySection", true, false) != null, "history recording matched");
        var section = Named<Control>(history, "ReplayHistorySection");
        var run = ReplayStore.ListRuns().First(r => r.Seed == "REPLAYPROOF");
        var battle = run.Rooms.Last(r => r.HasCombat);
        var floor = history.FindChildren("*", "", true, false).OfType<NMapPointHistoryEntry>().First(f => f.FloorNum == battle.Floor);
        floor.EmitSignal(NClickableControl.SignalName.Released, floor);
        var turns = Named<OptionButton>(section, "HistoryTurnPicker");
        if (turns.ItemCount < 2) throw new InvalidDataException("Missing recorded turns");
        turns.Select(1);
        turns.EmitSignal(OptionButton.SignalName.ItemSelected, 1L);
        var watch = Named<Button>(section, "HistoryWatchMoment");
        string expected = locale switch { "zhs" => "观看此刻", "zht" => "觀看此刻", "jpn" => "この場面を再生", "deu" => "Stelle abspielen", _ => "Watch moment" };
        if (watch.Text != expected || watch.GetThemeStylebox("normal") is not StyleBoxTexture { Texture: not null } ||
            watch.GetThemeFont("font") is SystemFont || !watch.IsVisibleInTree()) throw new InvalidDataException("Wrong skin, font or locale: " + watch.Text);
        await Shot("history");
        watch.EmitSignal(BaseButton.SignalName.Pressed);
        await JourneyAcceptance.Wait(() => ReplayPlayer.IsReady && ReplayPlayer.IsPaused && !ReplayPlayer.IsSeeking, "seek selected card");
        var compact = Named<Button>(root, "CompactReplayPlay");
        await JourneyAcceptance.Wait(compact.IsVisibleInTree, "compact transport");
        await Shot("playback");
        Named<Button>(root, "CollapseReplay").EmitSignal(BaseButton.SignalName.Pressed);
        await JourneyAcceptance.Wait(() => Named<HSlider>(root,"ReplayTimeline").IsVisibleInTree(), "expanded timeline");
        Named<Button>(root, "BackToLibrary").EmitSignal(BaseButton.SignalName.Pressed);
        await JourneyAcceptance.Wait(() => !ReplayPlayer.IsActive && root.FindChild("HistoryTurnPicker", true, false) != null, "restore history floor and turn");
        if (Named<OptionButton>(root,"HistoryTurnPicker").Selected != 1) throw new InvalidDataException("Lost selected turn");
        var library = Named<Button>(root,"HistoryLibrary");
        library.EmitSignal(BaseButton.SignalName.Pressed);
        await JourneyAcceptance.Wait(() => UiAcceptance.HasLoadedRuns(root.GetNodeOrNull<Window>("ReplayTheSpireLibrary")), "open library at recorded floor");
        var window = root.GetNode<Window>("ReplayTheSpireLibrary");
        var export = Named<MenuButton>(window,"ExportOptions");
        if (!window.GetVisibleRect().Encloses(export.GetGlobalRect())) throw new InvalidDataException("Export menu outside window");
        await Shot("library");
        export.ShowPopup();
        if (export.GetPopup().ItemCount < 5) throw new InvalidDataException("Missing export actions");
        export.GetPopup().Hide();
        window.EmitSignal(Window.SignalName.CloseRequested);
        GD.Print("REPLAY_HISTORY_WATCH_PASS locale=" + locale);
    }
}
