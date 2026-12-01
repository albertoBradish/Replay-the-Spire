using Godot;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen;
using SpireReplay;
using SpireReplay.Playback;

namespace ReplayHarness;

internal static class HistoryUiAcceptance
{
    private static void CheckReplayTrail(Window root)
    {
        // A bounded jump exercises the native interpolation path without exhausting memory.
        var parent = new Node2D();
        var trail = new NCardTrail();
        parent.AddChild(trail);
        root.AddChild(parent);
        try
        {
            for (int i = 0; i < 4; i++)
            {
                parent.Position = new Vector2(i * 20, 0);
                trail._Process(.016);
            }
            if (trail.GetPointCount() != 4) throw new InvalidDataException("Normal trail lost points");
            parent.Position = new Vector2(20000, 0);
            trail._Process(.016);
            if (trail.GetPointCount() != 1) throw new InvalidDataException("Trail interpolated across the replay jump");
            trail.Hide();
            trail.Show();
            parent.Position += new Vector2(20, 0);
            trail._Process(.016);
            if (trail.GetPointCount() != 1) throw new InvalidDataException("Trail did not recover after visibility reset");
            GD.Print("REPLAY_TRAIL_GUARD_PASS");
        }
        finally { parent.Free(); }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool PostMessageW(nint window, uint message, nuint key, nint flags);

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
        CheckReplayTrail(root);
        var compact = Named<Button>(root, "CompactReplayPlay");
        await JourneyAcceptance.Wait(compact.IsVisibleInTree, "compact transport");
        await Shot("playback");
        var expand = root.FindChildren("*", "Button", true, false).OfType<Button>()
            .First(b => b.IsVisibleInTree() && b.Text == Named<Button>(root, "CollapseReplay").Text);
        expand.EmitSignal(BaseButton.SignalName.Pressed);
        var slider = Named<HSlider>(root, "ReplayTimeline");
        await JourneyAcceptance.Wait(() => slider.IsVisibleInTree() && slider.Editable, "expanded timeline");
        if (locale == "zhs") await Shot("expanded");
        slider.GrabFocus();
        async Task Seek(uint key, uint scanCode, int node)
        {
            var handle = (nint)DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle, root.GetWindowId());
            var flags = 1 | (scanCode << 16) | (1u << 24);
            if (!slider.HasFocus() || !PostMessageW(handle, 0x0100, key, (nint)flags) ||
                !PostMessageW(handle, 0x0101, key, (nint)(flags | 0xC0000000u)))
                throw new InvalidOperationException("Could not send keyboard input to the isolated game");
            await JourneyAcceptance.Wait(() => ReplayPlayer.IsReady && ReplayPlayer.IsPaused && !ReplayPlayer.IsSeeking &&
                ReplayPlayer.CurrentDecision == node - 1 && (int)slider.Value == node && slider.Editable, "keyboard timeline node " + node);
        }
        await Seek(0x24, 0x47, 1); // Home
        await Seek(0x27, 0x4D, 2); // Right
        await Seek(0x25, 0x4B, 1); // Left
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
        if (locale == "zhs") await Shot("export");
        export.GetPopup().Hide();
        Named<Button>(window, "CardTotals").EmitSignal(BaseButton.SignalName.Pressed);
        await JourneyAcceptance.Wait(() => window.FindChild("CardTotalsList", true, false) is ItemList { ItemCount: > 0 }, "card statistics");
        var totals = Named<ItemList>(window, "CardTotalsList");
        totals.Select(0);
        totals.EmitSignal(ItemList.SignalName.ItemSelected, 0L);
        if (locale == "zhs") await Shot("statistics");
        Named<Button>(window, "ViewCardDetails").EmitSignal(BaseButton.SignalName.Pressed);
        if (Named<ItemList>(window, "CardMomentList").ItemCount == 0) throw new InvalidDataException("No recorded card moments");
        if (locale == "zhs") await Shot("card-detail");
        window.EmitSignal(Window.SignalName.CloseRequested);
        GD.Print("REPLAY_HISTORY_WATCH_PASS locale=" + locale);
    }
}
