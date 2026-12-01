using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using SpireReplay.Playback;
using static SpireReplay.Interface.ReplayStyle;

namespace SpireReplay.Interface;

internal sealed class ReplayHistory
{
    private const string Mount = "ReplayHistorySection";
    private readonly VBoxContainer sheet = Column(6);
    private readonly VBoxContainer choices = Column(4);
    private readonly Label caption = Text("", 22);
    private readonly Button watch;
    private readonly RunInfo run;
    private readonly long start;
    private RoomInfo? room;
    private ReplayEvent? selected;
    private bool opening;

    internal static void Install(Harmony harmony)
    {
        harmony.Patch(AccessTools.Method(typeof(NRunHistory), "RefreshAndSelectRun"),
            prefix: new HarmonyMethod(typeof(ReplayHistory), nameof(ClearPrevious)));
        harmony.Patch(AccessTools.Method(typeof(NRunHistory), "DisplayRun"),
            postfix: new HarmonyMethod(typeof(ReplayHistory), nameof(Attach)));
    }

    private static void ClearPrevious(NRunHistory __instance)
    {
        var section = __instance.FindChild(Mount, true, false);
        if (section != null) { section.GetParent().RemoveChild(section); section.QueueFree(); }
    }

    private static void Attach(NRunHistory __instance, RunHistory history)
    {
        if (history.Players.Count != 1 || __instance.GetNodeOrNull<VBoxContainer>("ScreenContents/Content/Container") is not { } content) return;
        // Only an exact recording identity may enable playback for a vanilla history entry.
        var id = ReplayStore.RunId(ReplayStore.RunKey(history.StartTime, history.Seed,
            history.Players[0].Character.ToString(), GameEnvironment.Build, GameEnvironment.Mods));
        var run = ReplayStore.FindRun(id);
        if (run == null || run.Rooms.Count == 0) return;
        var section = new ReplayHistory(run, history.StartTime);
        content.AddChild(section.sheet);
        var relics = __instance.GetNodeOrNull<Control>("%RelicHistory");
        if (relics?.GetParent() == content) content.MoveChild(section.sheet, relics.GetIndex());
        foreach (var floor in __instance.FindChildren("*", "", true, false).OfType<NMapPointHistoryEntry>())
        {
            if (floor.IsQueuedForDeletion() || !floor.IsInsideTree()) continue;
            floor.Released += _ => { if (GodotObject.IsInstanceValid(section.sheet) && section.sheet.IsInsideTree()) section.Floor(floor.FloorNum); };
        }
        if (returnTo is { } target && target.Id == run.Id)
        {
            returnTo = null;
            section.Floor(target.Floor, target.Room, target.Decision);
        }
    }

    private ReplayHistory(RunInfo run, long start)
    {
        this.run = run;
        this.start = start;
        sheet.Name = Mount;
        var head = Row(12);
        sheet.AddChild(head);
        head.AddChild(caption);
        caption.Text = T("回放 · 选择上方楼层", "Replay · Select a floor above");
        caption.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        caption.CustomMinimumSize = new Vector2(0, 48);
        watch = Action(T("观看此刻", "Watch moment"), Watch, true);
        watch.Name = "HistoryWatchMoment";
        SizeAction(watch);
        ReplayIcons.Set(watch, ReplaySymbol.Play);
        watch.CustomMinimumSize = new Vector2(72, 52);
        watch.Hide();
        head.AddChild(watch);
        var library = Action(T("回放库", "Replay library"), () => ReplayUi.Open(sheet.GetTree(), run.Id, room?.Index));
        library.Name = "HistoryLibrary";
        SizeAction(library);
        ReplayIcons.Set(library, ReplaySymbol.History);
        library.CustomMinimumSize = new Vector2(72, 52);
        head.AddChild(library);
        sheet.AddChild(choices);
    }

    private static void SizeAction(Button button)
    {
        Typeface(button, 24);
        button.CustomMinimumSize = new Vector2(185, 52);
    }

    private void Floor(int number, int? visit = null, int? decision = null)
    {
        if (opening) return;
        Clear(choices);
        selected = null;
        var visits = run.Rooms.Where(r => r.Floor == number).ToList();
        room = visits.FirstOrDefault(r => r.Index == visit) ?? visits.FirstOrDefault(r => r.HasCombat) ?? visits.LastOrDefault();
        watch.Visible = room != null && (room.HasCombat || room.HasCheckpoint);
        if (room == null) { caption.Text = T("本层没有回放记录。", "No replay on this floor."); return; }
        caption.Text = ReplayBrowser.FloorLabel(room) + "  ·  " + ReplayNames.Room(room);
        var filters = Row();
        choices.AddChild(filters);
        if (visits.Count > 1)
        {
            var picker = new OptionButton();
            StyleButton(picker);
            SizeAction(picker);
            foreach (var r in visits) picker.AddItem(ReplayNames.Room(r));
            picker.Select(visits.IndexOf(room));
            picker.ItemSelected += i => Floor(number, visits[(int)i].Index);
            filters.AddChild(picker);
        }
        List<ReplayEvent> events;
        try { events = ReplayStore.LoadEvents(run.Id, room.Index); }
        catch (Exception e) when (e is IOException or System.Text.Json.JsonException or InvalidDataException)
        { caption.Text = T("读取回放失败", "Could not load replays"); watch.Hide(); return; }
        var plays = events.Where(e => e.Kind is "play" or "auto" && e.ActionIndex.HasValue).GroupBy(e => e.Turn).ToArray();
        ReplayIcons.Set(watch, ReplaySymbol.Play, T("观看本层", "Watch floor"));
        if (!room.HasCombat || plays.Length == 0) return;
        var turns = new OptionButton { Name = "HistoryTurnPicker" };
        StyleButton(turns);
        SizeAction(turns);
        filters.AddChild(turns);
        foreach (var group in plays) turns.AddItem(F("第 {0} 回合", "Turn {0}", group.Key));
        var cards = new HFlowContainer { Name = "HistoryCardMoments" };
        choices.AddChild(cards);
        var hint = Text("", 18, true);
        choices.AddChild(hint);
        void ShowTurn(int index, int? preferred)
        {
            Clear(cards);
            selected = null;
            Label? highlighted = null;
            void Select(ReplayEvent ev, Label? text, int ordinal)
            {
                if (highlighted != null) highlighted.RemoveThemeColorOverride("font_color");
                selected = ev;
                highlighted = text;
                highlighted?.AddThemeColorOverride("font_color", Gold);
                hint.Text = F("第 {0} 手 · {1}", "Play {0} · {1}", ordinal, ReplayNames.Event(ev));
                ReplayIcons.Set(watch, ReplaySymbol.Play, T("观看此刻", "Watch moment"));
            }
            int count = 0;
            foreach (var ev in plays[index])
            {
                int ordinal = ++count;
                Label? label = null;
                if (ReplayNames.CardModel(ev.Card) is { } model)
                {
                    var entry = NDeckHistoryEntry.Create(model, 1);
                    entry.CustomMinimumSize = new Vector2(140, 40);
                    cards.AddChild(entry);
                    label = entry.GetNode<Label>("%Label");
                    entry.CustomMinimumSize = new Vector2(Math.Max(140, label.GetThemeFont("font").GetStringSize(model.Title, fontSize: label.GetThemeFontSize("font_size")).X + 62), 40);
                    entry.Clicked += _ => Select(ev, label, ordinal);
                }
                else cards.AddChild(Action(ReplayNames.Event(ev), () => Select(ev, null, ordinal)));
                if (selected == null || preferred == ev.ActionIndex) Select(ev, label, ordinal);
            }
        }
        int turn = Math.Max(0, Array.FindIndex(plays, group => group.Any(e => e.ActionIndex == decision)));
        turns.Select(turn);
        turns.ItemSelected += i => ShowTurn((int)i, null);
        ShowTurn(turn, decision);
    }

    private sealed record Destination(string Id, long Start, int Floor, int Room, int? Decision);
    private static Destination? returnTo;

    private async void Watch()
    {
        if (room == null || opening) return;
        opening = true;
        var tree = sheet.GetTree();
        var target = new Destination(run.Id, start, room.Floor, room.Index, selected?.ActionIndex);
        var toolbar = new ReplayToolbar(tree, run, room, false, (last, index) =>
            Restore(tree, target with { Floor = last.Floor, Room = last.Index, Decision = target.Room == last.Index ? target.Decision : index }));
        try { toolbar.Show(); await toolbar.OpenRoomAsync(room, 0, target.Decision); }
        catch (Exception e)
        {
            toolbar.Remove();
            if (ReplayPlayer.IsActive) await ReplayPlayer.StopAsync();
            if (GodotObject.IsInstanceValid(sheet) && sheet.IsInsideTree())
            { opening = false; caption.Text = e.GetBaseException().Message; }
            else ReplayUi.Open(tree, run.Id, target.Room);
        }
    }

    private static void Restore(SceneTree tree, Destination target)
    {
        var menu = NGame.Instance?.MainMenu;
        var names = SaveManager.Instance.GetAllRunHistoryNames().AsEnumerable().Reverse().ToList();
        int index = names.FindIndex(n => Path.GetFileNameWithoutExtension(n) == target.Start.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (menu == null || index < 0) { ReplayUi.Open(tree, target.Id, target.Room); return; }
        returnTo = target;
        try
        {
            var stack = menu.SubmenuStack;
            stack.PushSubmenuType<NCompendiumSubmenu>();
            var history = stack.PushSubmenuType<NRunHistory>();
            if (index > 0) AccessTools.Method(typeof(NRunHistory), "RefreshAndSelectRun").Invoke(history, [index]);
        }
        finally { returnTo = null; }
    }
}
