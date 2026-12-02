using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Runs;
using SpireReplay.Playback;
using System.Diagnostics;
using static SpireReplay.Interface.ReplayStyle;

namespace SpireReplay.Interface;

internal sealed class ReplayToolbar
{
    private readonly SceneTree tree;
    private readonly Action<RoomInfo, int?>? returnToHistory;
    private readonly VBoxContainer dock = Column(2);
    private readonly HBoxContainer compactHead = Row(6);
    private readonly Label compactPosition = Text("", 22);
    private readonly Button compactRate;
    private readonly Button dockPlay;
    private readonly Button dockStep;
    private readonly HSlider scrub = new() { Name = "ReplayTimeline", Step = 1, MinValue = 1, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
    private Control? covered;
    private bool dragging;
    private bool cleanFrame;
    private readonly RunInfo run;
    private RoomInfo room;
    private readonly CanvasLayer layer = new() { Layer = 101, ProcessMode = Node.ProcessModeEnum.Always };
    private readonly Label position = Text("", 14);
    private readonly Label note = Text("", 13, true);
    private readonly Button pause;
    private readonly Button step;
    private readonly Button previous;
    private readonly Button next;
    private readonly Button snapshot;
    private readonly Button exit;
    private readonly Button collapse;
    private readonly Button cancelAlbum;
    private readonly OptionButton speed = new();
    private readonly OptionButton floors = new();
    private readonly Button continuousPlay = new();
    private readonly PanelContainer summary = Panel(Ink, 16);
    private readonly VBoxContainer summaryBody = Column();
    private readonly PanelContainer panel = Panel(Ink, 8);
    private readonly VBoxContainer sheet = Column(4);
    private readonly HFlowContainer buttons = new();
    private int[] turns;
    private bool busy;
    private bool stopping;
    private bool collapsed;
    private bool captureRequested;
    private CancellationTokenSource? album;
    private TimeSpan albumOpening;
    private string previousStatus = "";
    private bool summaryOnly;
    private ulong advanceAfter;
    private static readonly double[] Speeds = [0.5, 1, 2, 4];

    internal ReplayToolbar(SceneTree tree, RunInfo run, RoomInfo room, bool continuous)
        : this(tree, run, room, continuous, null) { }

    internal ReplayToolbar(SceneTree tree, RunInfo run, RoomInfo room, bool continuous, Action<RoomInfo, int?>? returnToHistory)
    {
        this.tree = tree;
        this.returnToHistory = returnToHistory;
        this.run = run;
        this.room = room;
        turns = ReplayStore.LoadEvents(run.Id, room.Index).Where(e => e.Turn > 0).Select(e => e.Turn).Distinct().Order().ToArray();
        layer.Name = "ReplayTheSpireControls";
        var inputShield = new ColorRect { Color = Colors.Transparent, MouseFilter = Control.MouseFilterEnum.Stop };
        layer.AddChild(inputShield);
        inputShield.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        inputShield.GuiInput += input => { if (input is InputEventMouseButton) inputShield.AcceptEvent(); };
        layer.AddChild(compactHead);
        compactHead.Hide();
        compactHead.AddChild(compactPosition);
        compactPosition.AddThemeColorOverride("font_color", Gold);
        compactPosition.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        compactRate = Action("1×", () => {
            var index = (Array.IndexOf(Speeds, ReplayPlayer.Speed) + 1) % Speeds.Length;
            ReplayPlayer.SetSpeed(Speeds[index]);
            speed.Select(index);
        });
        compactHead.AddChild(compactRate);
        var expand = ReplayIcons.Set(Action(T("展开", "Show"), Toggle), ReplaySymbol.Expand);
        expand.Name = "CompactReplayExpand";
        compactHead.AddChild(expand);
        var leave = Action(returnToHistory == null ? T("返回回放库", "Library") : T("返回历史", "Back to history"), Leave);
        compactHead.AddChild(ReplayIcons.Set(leave, ReplaySymbol.Back));
        foreach (var button in compactHead.GetChildren().OfType<Button>())
        {
            Typeface(button, 22);
            button.CustomMinimumSize = new Vector2(56, 46);
        }
        layer.AddChild(dock);
        dockPlay = Action("", () => ReplayPlayer.SetPaused(!ReplayPlayer.IsPaused), true);
        dockStep = Action(T("下一手", "Step"), () => ReplayPlayer.Step());
        dockPlay.Name = "CompactReplayPlay";
        dockStep.Name = "CompactReplayStep";
        Typeface(dockPlay, 24);
        Typeface(dockStep, 23);
        dockPlay.CustomMinimumSize = new Vector2(0, 60);
        dockStep.CustomMinimumSize = new Vector2(0, 48);
        dock.AddChild(dockPlay);
        dock.AddChild(ReplayIcons.Set(dockStep, ReplaySymbol.Step));
        dock.Hide();
        layer.AddChild(summary);
        summary.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        summary.OffsetLeft = -240; summary.OffsetRight = 240;
        summary.OffsetTop = -110; summary.OffsetBottom = 110;
        summary.AddChild(summaryBody);
        summary.Visible = false;
        layer.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop);
        panel.OffsetTop = 64;
        panel.OffsetBottom = 104;
        panel.AddChild(sheet);
        var head = Row();
        sheet.AddChild(head);
        position.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        head.AddChild(position);
        collapse = Action(T("收起", "Hide"), Toggle);
        collapse.Name = "CollapseReplay";
        exit = Action(returnToHistory == null ? T("返回回放库", "Library") : T("返回历史", "Back to history"), Leave);
        exit.Name = "BackToLibrary";
        head.AddChild(ReplayIcons.Set(collapse, ReplaySymbol.Collapse));
        head.AddChild(ReplayIcons.Set(exit, ReplaySymbol.Back));
        cancelAlbum = Action(T("停止导出", "Cancel export"), () => album?.Cancel());
        cancelAlbum.Name = "CancelAlbum";
        cancelAlbum.Visible = false;
        head.AddChild(cancelAlbum);
        var route = Row();
        sheet.AddChild(route);
        StyleButton(floors);
        floors.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        floors.FitToLongestItem = false;
        foreach (var r in run.Rooms) floors.AddItem($"{ReplayBrowser.FloorLabel(r)}    {ReplayNames.Room(r)}");
        floors.Select(run.Rooms.FindIndex(r => r.Index == room.Index));
        floors.ItemSelected += i => Go(run.Rooms[(int)i]);
        route.AddChild(floors);
        continuousPlay.Text = T("连续播放", "Autoplay floors");
        StyleToggle(continuousPlay);
        continuousPlay.ButtonPressed = continuous;
        continuousPlay.Toggled += _ => advanceAfter = 0;
        route.AddChild(continuousPlay);
        var timing = new Button { Text = T("保留思考时间", "Keep decision times"), ToggleMode = true, ButtonPressed = ReplayPlayer.OriginalTiming };
        StyleToggle(timing);
        timing.Toggled += value => ReplayPlayer.OriginalTiming = value;
        route.AddChild(timing);
        sheet.AddChild(buttons);
        previous = Action(T("上一回合", "Prev turn"), () => Seek(-1));
        pause = Action(T("暂停", "Pause"), () => ReplayPlayer.SetPaused(!ReplayPlayer.IsPaused), true);
        step = Action(T("下一手", "Step"), () => ReplayPlayer.Step());
        next = Action(T("下一回合", "Next turn"), () => Seek(1));
        pause.Name = "PauseReplay";
        step.Name = "StepReplay";
        ReplayIcons.Set(previous, ReplaySymbol.PrevTurn);
        ReplayIcons.Set(next, ReplaySymbol.NextTurn);
        ReplayIcons.Set(step, ReplaySymbol.Step);
        previous.Name = "PreviousTurn";
        next.Name = "NextTurn";
        pause.TooltipText = T("空格键暂停或继续", "Press Space to pause or resume");
        foreach (var item in new[] { previous, pause, step, next }) buttons.AddChild(item);
        StyleButton(speed);
        foreach (double s in Speeds) speed.AddItem($"{s:0.#}×");
        speed.Select(1);
        speed.ItemSelected += index => ReplayPlayer.SetSpeed(Speeds[(int)index]);
        buttons.AddChild(speed);
        snapshot = Action(T("截取此刻", "Save frame"), SaveFrame);
        buttons.AddChild(snapshot);
        StyleTimeline(scrub);
        sheet.AddChild(scrub);
        scrub.TooltipText = T("定位决策节点", "Seek to a decision");
        scrub.DragStarted += () => dragging = true;
        scrub.DragEnded += changed => { dragging = false; if (changed) SeekDecision(); };
        sheet.AddChild(note);
        if (returnToHistory != null) Toggle();
        note.Visible = false;
    }

    internal void Show()
    {
        tree.Root.AddChild(layer);
        tree.Root.SizeChanged += Resize;
        tree.Root.WindowInput += OnWindowInput;
        layer.TreeExiting += () =>
        {
            tree.Root.SizeChanged -= Resize;
            tree.Root.WindowInput -= OnWindowInput;
        };
        var timer = new Godot.Timer
        {
            WaitTime = 0.22, ProcessMode = Node.ProcessModeEnum.Always, IgnoreTimeScale = true
        };
        layer.AddChild(timer);
        timer.Timeout += Refresh;
        timer.Start();
        Resize();
        Refresh();
    }

    internal async Task OpenRoomAsync(RoomInfo target, int turn, int? decision = null)
    {
        busy = true;
        long started = Stopwatch.GetTimestamp();
        try
        {
            var data = ReplayStore.LoadRoom(run.Id, target.Index);
            room = target;
            floors.Select(run.Rooms.FindIndex(r => r.Index == room.Index));
            turns = data.Events.Where(e => e.Turn > 0).Select(e => e.Turn).Distinct().Order().ToArray();
            summaryOnly = false;
            advanceAfter = 0;
            summary.Visible = false;
            previousStatus = "";
            if (data.Combat is { Length: > 0 } combat)
            {
                if (decision is > 0) await ReplayPlayer.PlayDecisionAsync(combat, decision.Value, data.Events, galleryCapture: album != null);
                else await ReplayPlayer.PlayAsync(combat, turn, data.Events);
            }
            else if (data.Checkpoint is { Length: > 0 } checkpoint)
                await ReplayPlayer.PlayRoomAsync(checkpoint, data.Events, decision ?? 0, galleryCapture: album != null);
            else
            {
                if (ReplayPlayer.IsActive) await ReplayPlayer.StopAsync();
                summaryOnly = true;
                Clear(summaryBody);
                summaryBody.AddChild(Text($"{ReplayBrowser.FloorLabel(room)}  ·  {ReplayNames.Room(room)}", 21));
                var list = new ItemList { CustomMinimumSize = new Vector2(340, 160) };
                Typeface(list);
                summaryBody.AddChild(list);
                foreach (var e in data.Events)
                    list.AddItem(e.DecisionSeconds.HasValue ? $"{ReplayNames.Event(e)}    {e.DecisionSeconds:F1} s" : ReplayNames.Event(e));
                if (list.ItemCount == 0) list.AddItem(T("本层没有决策记录。", "No recorded choices on this floor."));
                summary.Visible = true;
                Feedback(T("楼层决策记录", "Recorded floor decisions"));
            }
        }
        finally
        {
            if (album != null) albumOpening += Stopwatch.GetElapsedTime(started);
            busy = false;
        }
    }

    private async void Go(RoomInfo destination)
    {
        if (busy || stopping || album != null || captureRequested) return;
        try { await OpenRoomAsync(destination, 0); }
        catch (Exception e)
        {
            continuousPlay.ButtonPressed = false;
            Feedback(e.GetBaseException().Message);
        }
    }

    private void OnWindowInput(InputEvent input)
    {
        if (input is not (InputEventKey or InputEventJoypadButton or InputEventJoypadMotion)) return;
        if (floors.GetPopup().Visible || speed.GetPopup().Visible) return;
        tree.Root.SetInputAsHandled();
        var key = input switch
        {
            InputEventKey { Pressed: true, Echo: false } k => k.Keycode,
            InputEventJoypadButton { Pressed: true } j => j.ButtonIndex switch
            {
                JoyButton.A => Key.Enter, JoyButton.B => Key.Escape,
                JoyButton.DpadLeft => Key.Left, JoyButton.DpadUp => Key.Up,
                JoyButton.DpadRight => Key.Right, JoyButton.DpadDown => Key.Down, _ => Key.None
            },
            _ => Key.None
        };
        if (key == Key.Escape)
        {
            if (album != null) album.Cancel();
            else Leave();
            return;
        }
        if (busy || album != null || stopping) return;
        if (key == Key.Space && ReplayPlayer.IsReady)
        {
            ReplayPlayer.SetPaused(!ReplayPlayer.IsPaused);
            return;
        }
        var focused = tree.Root.GuiGetFocusOwner();
        if (focused == scrub && scrub.Editable && key is Key.Left or Key.Right or Key.Home or Key.End)
        {
            scrub.Value = key switch { Key.Left => scrub.Value - 1, Key.Right => scrub.Value + 1, Key.Home => scrub.MinValue, _ => scrub.MaxValue };
            SeekDecision();
            return;
        }
        if (key is not (Key.Tab or Key.Left or Key.Right or Key.Up or Key.Down or Key.Enter or Key.KpEnter)) return;
        var controls = layer.FindChildren("*", "Control", true, false).OfType<Control>()
            .Where(c => c.IsVisibleInTree() && (c is BaseButton { Disabled: false } || c == scrub && scrub.Editable)).ToArray();
        if (controls.Length == 0) return;
        int current = Array.IndexOf(controls, focused);
        if (current >= 0 && key is Key.Enter or Key.KpEnter)
        {
            var control = controls[current];
            if (control is OptionButton selector) selector.ShowPopup();
            else if (control is BaseButton { ToggleMode: true } toggle) toggle.ButtonPressed = !toggle.ButtonPressed;
            else if (control is BaseButton action) action.EmitSignal(BaseButton.SignalName.Pressed);
            return;
        }
        bool back = key is Key.Left or Key.Up || key == Key.Tab && input is InputEventKey { ShiftPressed: true };
        int index = current < 0 ? 0 : (current + controls.Length + (back ? -1 : 1)) % controls.Length;
        controls[index].GrabFocus();
    }

    internal void Remove()
    {
        if (!GodotObject.IsInstanceValid(layer) || layer.IsQueuedForDeletion()) return;
        RevealEndTurn();
        layer.Hide();
        layer.QueueFree();
    }

    private void Refresh()
    {
        int turn = ReplayPlayer.CurrentTurn;
        position.Text = room.HasCombat ? $"{F("第 {0} 回合", "Turn {0}", turn)}    ·    {ReplayPlayer.CurrentEvent}/{ReplayPlayer.EventCount}" :
            summaryOnly ? T("决策记录", "Decisions") : $"{T("选择", "Choice")} {ReplayPlayer.CurrentEvent}/{ReplayPlayer.EventCount}";
        bool canPlay = ReplayPlayer.IsActive && ReplayPlayer.IsReady && !busy && !stopping && album == null;
        bool paused = ReplayPlayer.IsPaused;
        ReplayIcons.Set(pause, paused ? ReplaySymbol.Play : ReplaySymbol.Pause, paused ? T("继续", "Resume") : T("暂停", "Pause"), T("空格键暂停或继续", "Press Space to pause or resume"));
        pause.Disabled = !canPlay || ReplayPlayer.IsFinished;
        step.Disabled = !canPlay || !ReplayPlayer.CanStep;
        RefreshDock(canPlay, paused);
        if (!cleanFrame)
        {
            var top = collapsed && album == null ? NRun.Instance?.GlobalUi?.TopBar : null;
            var left = top?.GetNodeOrNull<Control>("LeftAlignedStuff");
            var right = top?.GetNodeOrNull<Control>("RightAlignedStuff");
            bool fits = false;
            if (left != null && right != null && top!.IsVisibleInTree())
            {
                float from = left.GetChildren().OfType<Control>().Where(c => c.Visible && c.Size.X > 0)
                    .Select(c => c.GetGlobalRect().End.X).DefaultIfEmpty(left.GlobalPosition.X).Max() + 12;
                float until = right.GetChildren().OfType<Control>().Where(c => c.Visible && c.Size.X > 0 && c.Name != "Padding" && c.Name != "SaveIndicator")
                    .Select(c => c.GetGlobalRect().Position.X).DefaultIfEmpty(right.GetGlobalRect().End.X).Min() - 12;
                compactPosition.Text = F("第 {0} 回合", "Turn {0}", turn) + " · " + (paused ? T("已暂停", "Paused") : T("播放中", "Playing"));
                if (ReplayPlayer.IsFinished) compactPosition.Text = T("已播完", "Finished");
                else if (!room.HasCombat) compactPosition.Text = position.Text;
                compactRate.Text = $"{ReplayPlayer.Speed:0.#}×";
                float necessary = compactHead.GetCombinedMinimumSize().X + 135;
                if (until - from >= necessary)
                {
                    fits = true;
                    compactHead.Size = new Vector2(until - from, compactHead.GetCombinedMinimumSize().Y);
                    compactHead.Position = new Vector2(from, Math.Max(0, left.GetGlobalRect().GetCenter().Y - compactHead.Size.Y / 2));
                }
            }
            compactHead.Visible = fits;
            panel.Visible = !fits;
        }
        scrub.Visible = !collapsed && ReplayPlayer.DecisionCount > 0 && !summaryOnly;
        scrub.Editable = canPlay && !ReplayPlayer.IsSeeking;
        if (!dragging)
        {
            scrub.MaxValue = Math.Max(1, ReplayPlayer.DecisionCount);
            scrub.SetValueNoSignal(UpcomingDecision);
        }
        previous.Visible = next.Visible = room.HasCombat;
        previous.Disabled = !canPlay || !turns.Any(t => t < turn);
        next.Disabled = !canPlay || !turns.Any(t => t > turn);
        snapshot.Disabled = !canPlay || captureRequested;
        speed.Disabled = !canPlay;
        var currentStatus = ReplayPlayer.Status;
        if (previousStatus != currentStatus && album == null && !summaryOnly)
        {
            previousStatus = currentStatus;
            Feedback(currentStatus);
        }
        floors.Disabled = continuousPlay.Disabled = busy || album != null || stopping || captureRequested;
        bool completed = summaryOnly || ReplayPlayer.IsFinished && !ReplayPlayer.HasError;
        if (completed && !floors.Disabled && continuousPlay.ButtonPressed)
        {
            if (advanceAfter == 0) advanceAfter = Time.GetTicksMsec() + (summaryOnly ? 4000UL : 1300UL);
            if (Time.GetTicksMsec() >= advanceAfter)
            {
                int i = run.Rooms.FindIndex(r => r.Index == room.Index) + 1;
                if (i > 0 && i < run.Rooms.Count) Go(run.Rooms[i]);
                else
                {
                    continuousPlay.ButtonPressed = false;
                    Feedback(T("整局已播完。", "End of run."));
                }
            }
        }
    }

    private void RevealEndTurn()
    {
        if (GodotObject.IsInstanceValid(covered)) covered!.Show();
        covered = null;
    }

    private void RefreshDock(bool canPlay, bool paused)
    {
        var end = collapsed && !cleanFrame && album == null && !stopping ? NCombatRoom.Instance?.Ui?.EndTurnButton : null;
        var visuals = end?.GetNodeOrNull<Control>("Visuals");
        if (covered != visuals) RevealEndTurn();
        dock.Visible = end != null && visuals != null && end.IsVisibleInTree() && !ReplayPlayer.IsFinished;
        if (!dock.Visible) { RevealEndTurn(); return; }
        if (covered == null && visuals!.Visible) { covered = visuals; visuals.Hide(); }
        var rect = end!.GetGlobalRect();
        const float width = 100;
        dock.Size = new Vector2(width, 0);
        dock.Position = new Vector2(Math.Clamp(rect.GetCenter().X - width / 2, 0, Math.Max(0, tree.Root.GetVisibleRect().Size.X - width)),
            Math.Clamp(rect.GetCenter().Y - 30, 0, Math.Max(0, tree.Root.GetVisibleRect().Size.Y * .80f)));
        ReplayIcons.Set(dockPlay, paused ? ReplaySymbol.Play : ReplaySymbol.Pause, paused ? T("继续播放", "Resume playback") : T("暂停回放", "Pause replay"));
        dockPlay.Disabled = !canPlay;
        dockStep.Disabled = !canPlay || !paused;
    }

    // The player pauses immediately before the selected action.
    private static int UpcomingDecision => Math.Min(ReplayPlayer.CurrentDecision + 1, ReplayPlayer.DecisionCount);

    private async void SeekDecision()
    {
        if (!scrub.Editable || busy || stopping || (int)scrub.Value == UpcomingDecision && !ReplayPlayer.IsFinished) return;
        busy = true;
        try { await ReplayPlayer.SeekDecisionAsync((int)scrub.Value); }
        catch (Exception e) { Feedback(e.GetBaseException().Message); }
        finally { busy = false; }
    }

    private void Toggle()
    {
        collapsed = !collapsed;
        buttons.Visible = !collapsed;
        scrub.Visible = !collapsed && ReplayPlayer.DecisionCount > 0;
        if (!collapsed) { RevealEndTurn(); dock.Hide(); compactHead.Hide(); panel.Show(); }
        floors.GetParent<Control>().Visible = !collapsed;
        note.Visible = !collapsed && note.Text.Length > 0;
        ReplayIcons.Set(collapse, collapsed ? ReplaySymbol.Expand : ReplaySymbol.Collapse, collapsed ? T("展开", "Show") : T("收起", "Hide"));
        Resize();
    }

    private void Resize()
    {
        float factor = ReadabilityScale(tree.Root);
        float width = Math.Max(260, Math.Min(collapsed ? 390 : 660, tree.Root.GetVisibleRect().Size.X / factor - 24));
        panel.Scale = Vector2.One * factor;
        panel.PivotOffset = new Vector2(width / 2, 0);
        panel.OffsetLeft = -width / 2;
        panel.OffsetRight = width / 2;
        panel.ResetSize();
        // Keep the anchor width after resetting any extra height from a wrapped toolbar.
        panel.OffsetLeft = -width / 2;
        panel.OffsetRight = width / 2;
        summary.Scale = Vector2.One * factor;
        summary.PivotOffset = summary.Size / 2;
    }

    private async void Seek(int direction)
    {
        if (busy || stopping) return;
        int current = ReplayPlayer.CurrentTurn;
        int target = direction < 0 ? turns.LastOrDefault(t => t < current) : turns.FirstOrDefault(t => t > current);
        if (target <= 0) return;
        busy = true;
        Refresh();
        try { await ReplayPlayer.SeekTurnAsync(target); }
        catch (Exception e) { Feedback(e.GetBaseException().Message); }
        finally { busy = false; }
    }

    private async void Leave()
    {
        if (stopping || busy || captureRequested) return;
        stopping = true;
        exit.Disabled = true;
        try
        {
            int decision = ReplayPlayer.CurrentCombatDecision;
            await ReplayPlayer.StopAsync();
            Remove();
            if (returnToHistory != null) returnToHistory(room, decision);
            else ReplayUi.Open(tree, run.Id, room.Index);
        }
        catch (Exception e)
        {
            stopping = false;
            exit.Disabled = false;
            Feedback(e.GetBaseException().Message);
        }
    }

    private async void SaveFrame()
    {
        if (captureRequested || stopping || busy || album != null) return;
        captureRequested = true;
        bool wasPaused = ReplayPlayer.IsPaused;
        int turn = ReplayPlayer.CurrentTurn;
        int action = ReplayPlayer.CurrentEvent;
        try
        {
            ReplayPlayer.SetPaused(true);
            await WriteFrame($"t{turn:D3}-e{action:D5}-{DateTime.UtcNow:yyyyMMddHHmmssfff}.png", CancellationToken.None);
            Feedback(T("已保存原生画面，可在本层图集中查看。", "Frame saved to this floor's gallery."));
        }
        catch (Exception e) { Feedback(e.GetBaseException().Message); }
        finally
        {
            if (GodotObject.IsInstanceValid(layer))
            {
                if (!wasPaused && ReplayPlayer.IsReady && !ReplayPlayer.IsFinished) ReplayPlayer.SetPaused(false);
            }
            captureRequested = false;
        }
    }

    internal Task<string> CaptureAlbumAsync() => PublishAlbumAsync(room.Index);

    internal Task<string> CaptureForumAsync() => PublishAlbumAsync(-1);

    private async Task<string> PublishAlbumAsync(int roomIndex)
    {
        string exports = ReplayStore.ExportsDirectory;
        Directory.CreateDirectory(exports);
        string unique = Guid.NewGuid().ToString("N");
        string pending = Path.Combine(exports, ".album-" + unique);
        string complete = Path.Combine(exports, $"Replay-{DateTime.Now:yyyyMMdd-HHmmss}-{unique[..8]}");
        string? reused = null;
        try
        {
            await WithAlbum(async token =>
            {
                ReplayStore.Flush();
                string presentation = $"{tree.Root.GetTexture().GetSize()}/{tree.Root.Size}/{TranslationServer.GetLocale()}/{System.Globalization.CultureInfo.CurrentUICulture.Name}";
                string key = await Task.Run(() => AlbumIndex.Key(run.Id, roomIndex, presentation, token), token);
                reused = await Task.Run(() => AlbumIndex.Find(key, token), token);
                if (reused != null) return;
                Directory.CreateDirectory(pending);
                var captureClock = Stopwatch.StartNew();
                for (int i = 0; i < run.Rooms.Count; i++)
                {
                    token.ThrowIfCancellationRequested();
                    var nextRoom = run.Rooms[i];
                    if (roomIndex >= 0 && roomIndex != nextRoom.Index) continue;
                    string count = $"{i + 1}/{run.Rooms.Count}  ·  {ReplayBrowser.FloorLabel(nextRoom)}   ";
                    Feedback(count + T("正在整理图集…", "Collecting frames…"));
                    if (!nextRoom.HasCombat && !nextRoom.HasCheckpoint) continue;
                    string dir = Path.Combine(pending, $"room-{nextRoom.Index:D4}");
                    Directory.CreateDirectory(dir);
                    try
                    {
                        await CaptureForumRoom(nextRoom, dir, token);
                    }
                    catch (InvalidDataException) when (!nextRoom.HasCombat)
                    {
                        // A room's recorded choices still produce a post when that native
                        // checkpoint cannot be reconstructed in the installed environment.
                        if (ReplayPlayer.IsActive) await ReplayPlayer.StopAsync();
                    }
                }
                await Task.Run(() => Gallery.WriteForum(run.Id, pending, token, roomIndex), token);
                token.ThrowIfCancellationRequested();
                Directory.Move(pending, complete);
                await Task.Run(() => AlbumIndex.Remember(key, complete));
                GD.Print($"[SpireReplay] Gallery export room_open_ms={albumOpening.TotalMilliseconds:F0} seek_capture_write_ms={(captureClock.Elapsed - albumOpening).TotalMilliseconds:F0}");
            });
            return reused ?? Path.Combine(complete, "index.html");
        }
        finally
        {
            if (Directory.Exists(pending)) Directory.Delete(pending, recursive: true);
        }
    }

    private async Task CaptureForumRoom(RoomInfo target, string directory, CancellationToken token)
    {
        var events = ReplayStore.LoadEvents(run.Id, target.Index);
        if (target.HasCombat)
        {
            var moment = Gallery.FeaturedCard(events);
            // Seek directly to the boundary after the featured action. The native
            // executor resolves all nested choices before it can pause there.
            int decision = moment == null ? 1 : moment.Decision + 1;
            Image? highlight = null;
            using (var hit = moment is { Damage: > 0 }
                ? new GalleryHit(tree, moment, () => HideFrameOverlays(albumFrame: true, combat: true))
                : null)
            {
                await OpenRoomAsync(target, 0, decision);
                await WaitAtDecision(token);
                if (ReplayPlayer.HasError) throw new InvalidDataException(ReplayPlayer.Status);
                highlight = hit?.Take();
            }
            using var hitFrame = highlight;
            var battle = new BattleTimeline(events);
            bool stillInCombat = !RewardChoices.Visible && NMapScreen.Instance?.IsOpen != true;
            if (hitFrame != null || stillInCombat)
            {
                string suffix = moment != null && (hitFrame != null || moment.Damage == 0)
                    ? $"-decision-{moment.Decision:D5}" : "";
                string filename = $"auto-{ReplayPlayer.CurrentEvent:D6}-turn-{(moment?.Turn ?? ReplayPlayer.CurrentTurn):D3}{suffix}.jpg";
                if (hitFrame != null)
                    SaveImage(hitFrame, directory, filename, png: false);
                else
                    await WriteFrame(filename, token, directory);
            }
            if (battle.After.Length == 0 || battle.After[0].Kind != "reward") return;
            int rewardDecision = ReplayPlayer.DecisionCount - battle.After.Length + 1;
            if (!ReplayPlayer.IsFinished && !RewardChoices.Visible)
            {
                // The hit already tells this room's story. Avoid simulating a long
                // tail purely to obtain an extra shot of the reward screen.
                if (!battle.After.Any(IsCardAnswer) && (hitFrame != null || stillInCombat) && rewardDecision - ReplayPlayer.CurrentDecision > 6) return;
                ReplayPlayer.AdvanceToPhoto(rewardDecision);
                await WaitAtDecision(token);
                if (ReplayPlayer.HasError) throw new InvalidDataException(ReplayPlayer.Status);
            }
            // The final boss can open a proceed-only reward screen without rendering a reward panel.
            if (NOverlayStack.Instance?.Peek() is NRewardsScreen { IsComplete: false })
                await WriteFrame("rewards.jpg", token, directory);
            await CaptureCardOffers(battle.After, rewardDecision, directory, token);
            return;
        }

        // A single map shot after the route is shown; an event or facility shot
        // while its options are still on screen, before choosing and leaving.
        int choice = events.FindIndex(e => e.Kind is "event" or "shop-open" or "camp-open" or "treasure");
        int route = events.FindIndex(e => e.Kind == "map");
        bool showMap = choice < 0 && route >= 0;
        int boundary = showMap ? route + 2 : Math.Max(1, choice + 1);
        await OpenRoomAsync(target, 0, boundary);
        await WaitAtDecision(token);
        if (ReplayPlayer.HasError) throw new InvalidDataException(ReplayPlayer.Status);
        MapCoord? point = null;
        if (showMap)
        {
            var parts = events[route].ActionKey.Split(',');
            if (parts.Length == 2 && int.TryParse(parts[0], out int col) && int.TryParse(parts[1], out int row))
                point = new MapCoord(col, row);
        }
        await WriteFrame(showMap ? $"choice-{route + 1:D5}.jpg" : "room.jpg", token, directory, route: point);
        await CaptureCardOffers(events, 1, directory, token);
    }

    private static bool IsCardAnswer(ReplayEvent entry) => entry.Kind == "reward" &&
        (entry.ActionKey.StartsWith("pick:", StringComparison.Ordinal) ||
         entry.ActionKey.StartsWith("alternative:", StringComparison.Ordinal) || entry.ActionKey == "skip-card");

    private async Task CaptureCardOffers(IReadOnlyList<ReplayEvent> entries, int firstDecision, string directory, CancellationToken token)
    {
        for (int i = 1; i < entries.Count; i++)
        {
            if (!IsCardAnswer(entries[i]) || !entries[i - 1].ActionKey.StartsWith("open:", StringComparison.Ordinal)) continue;
            int boundary = firstDecision + i;
            if (ReplayPlayer.IsFinished || boundary < ReplayPlayer.CurrentDecision + 1) continue;
            if (boundary > ReplayPlayer.CurrentDecision + 1)
            {
                ReplayPlayer.AdvanceToPhoto(boundary);
                await WaitAtDecision(token);
            }
            if (ReplayPlayer.HasError) throw new InvalidDataException(ReplayPlayer.Status);
            if (NOverlayStack.Instance?.Peek() is NCardRewardSelectionScreen { Visible: true })
                await WriteFrame($"rewards~cards-{i:D5}.jpg", token, directory);
        }
    }

    private async Task WithAlbum(Func<CancellationToken, Task> capture)
    {
        using var cancellation = new CancellationTokenSource();
        album = cancellation;
        albumOpening = TimeSpan.Zero;
        double savedSpeed = ReplayPlayer.Speed;
        bool originalTiming = ReplayPlayer.OriginalTiming;
        var game = NGame.Instance;
        var shake = game?.GetNodeOrNull<NScreenShake>("ScreenShake");
        float? shakeMultiplier = shake == null ? null :
            AccessTools.Field(typeof(NScreenShake), "_multiplier")?.GetValue(shake) as float?;
        cancelAlbum.Visible = true;
        exit.Disabled = collapse.Disabled = true;
        try
        {
            ReplayPlayer.OriginalTiming = false;
            ReplayPlayer.SetSpeed(8);
            // Accelerated impact effects can displace the camera beyond the viewport.
            if (shakeMultiplier.HasValue) game!.SetScreenshakeMultiplier(0);
            await capture(cancellation.Token);
        }
        finally
        {
            album = null;
            ReplayPlayer.OriginalTiming = originalTiming;
            ReplayPlayer.SetSpeed(savedSpeed);
            if (shakeMultiplier is float multiplier && GodotObject.IsInstanceValid(game))
                game!.SetScreenshakeMultiplier(multiplier);
            cancelAlbum.Visible = false;
            exit.Disabled = collapse.Disabled = false;
        }
    }

    private async Task WaitAtDecision(CancellationToken token)
    {
        var clock = Stopwatch.StartNew();
        while (ReplayPlayer.IsActive && !ReplayPlayer.IsPaused && !ReplayPlayer.IsFinished)
        {
            token.ThrowIfCancellationRequested();
            if (clock.Elapsed.TotalSeconds > 90)
                throw new TimeoutException(T("等待回放定位超时。", "Timed out waiting for the replay."));
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        }
        token.ThrowIfCancellationRequested();
        if (!ReplayPlayer.IsActive) throw new InvalidOperationException(T("回放已关闭。", "Replay closed."));
    }

    private async Task WriteFrame(string filename, CancellationToken token, string? destination = null, MapCoord? route = null)
    {
        if (DisplayServer.GetName().Equals("headless", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(T("请在图形窗口中截取画面。", "Open the graphical game to capture a frame."));
        bool albumFrame = destination != null;
        var map = albumFrame && NMapScreen.Instance?.IsOpen == true ? NMapScreen.Instance : null;
        var rewards = albumFrame && NOverlayStack.Instance?.Peek() is NRewardsScreen { IsComplete: false } screen ? screen : null;

        if (map != null)
        {
            AdvanceVisual(map, "_actAnimTween", 10);
            AdvanceVisual(map, "_tween", 1);
            if (route is { } point && RunManager.Instance.DebugOnlyGetState()?.Players.FirstOrDefault() is { } player)
            {
                RoomChoices.Ping(map, point, player);
                var ping = map.FindChildren("*", "", true, false).OfType<NMapPingVfx>().LastOrDefault();
                if (ping != null) AdvanceVisual(ping, "_tween", .16);
            }
        }
        else if (rewards != null)
        {
            AdvanceVisual(rewards, "_fadeTween", 1);
        }

        var restore = HideFrameOverlays(albumFrame, combat: albumFrame && map == null && rewards == null && NOverlayStack.Instance?.Peek() is not NCardRewardSelectionScreen, map: map != null);
        try
        {
            bool settleRoom = albumFrame && map == null && rewards == null;
            if (!settleRoom) await WaitForDraw(token);
            if (map != null && map.GetNodeOrNull<Control>("TheMap/Points") is not { Modulate.A: >= .98f })
                throw new InvalidDataException(T("地图节点尚未显示。", "The map points are not visible yet."));
            if (rewards != null && (!rewards.IsVisibleInTree() || rewards.GetNodeOrNull<Control>("Rewards") is not { Modulate.A: >= .98f }))
                throw new InvalidDataException(T("奖励尚未显示。", "The rewards are not visible yet."));

            using var image = settleRoom ? await ReadSettledRoom(token) : tree.Root.GetTexture().GetImage();
            SaveImage(image, destination ?? Gallery.FrameDirectory(run.Id, room.Index), filename, png: !albumFrame);
        }
        finally { restore(); }
    }

    private static void AdvanceVisual(Node owner, string field, double seconds)
    {
        if (AccessTools.Field(owner.GetType(), field)?.GetValue(owner) is Tween tween && tween.IsValid())
            tween.CustomStep(seconds);
    }

    private Action HideFrameOverlays(bool albumFrame, bool combat = false, bool map = false)
    {
        var caption = albumFrame ? tree.Root.GetNodeOrNull<CanvasLayer>("ReplayDecisionCaption") : null;
        bool captionVisible = caption?.Visible == true;
        var transition = albumFrame ? NGame.Instance?.Transition : null;
        bool transitionVisible = transition?.Visible == true;
        var scene = map ? NMapScreen.Instance : combat ? (Node?)NCombatRoom.Instance : null;
        var banners = scene?.GetChildren().OfType<Control>().Where(node => node.Visible &&
            node is NActBanner or NPlayerTurnBanner or NEnemyTurnBanner or NCombatStartBanner).ToArray() ?? [];
        bool panelVisible = panel.Visible;
        compactHead.Hide();
        cleanFrame = true;
        dock.Hide();
        RevealEndTurn();
        if (captionVisible) caption!.Hide();
        if (transitionVisible) transition!.Hide();
        panel.Hide();
        foreach (var banner in banners) banner.Hide();
        return () =>
        {
            foreach (var banner in banners)
                if (GodotObject.IsInstanceValid(banner) && !banner.IsQueuedForDeletion()) banner.Show();
            if (captionVisible && GodotObject.IsInstanceValid(caption)) caption!.Show();
            if (transitionVisible && GodotObject.IsInstanceValid(transition)) transition!.Show();
            cleanFrame = false;
            if (panelVisible && GodotObject.IsInstanceValid(panel)) panel.Show();
        };
    }

    private async Task WaitForDraw(CancellationToken token)
    {
        bool drawn = false;
        void Drawn() => drawn = true;
        RenderingServer.FramePostDraw += Drawn;
        try
        {
            var clock = Stopwatch.StartNew();
            while (!drawn)
            {
                token.ThrowIfCancellationRequested();
                if (clock.Elapsed.TotalSeconds > 10)
                    throw new TimeoutException(T("请恢复游戏窗口后重试截图。", "Restore the game window and try capturing again."));
                await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            }
        }
        finally { RenderingServer.FramePostDraw -= Drawn; }
    }

    private async Task<Image> ReadSettledRoom(CancellationToken token)
    {
        // Other facility layouts can still need process time to become visible.
        bool paused = tree.Paused;
        double scale = Engine.TimeScale;
        try
        {
            tree.Paused = false;
            Engine.TimeScale = 4;
            var clock = Stopwatch.StartNew();
            await tree.ToSignal(tree.CreateTimer(.08, true, false, true), SceneTreeTimer.SignalName.Timeout);
            do
            {
                await WaitForDraw(token);
                var image = tree.Root.GetTexture().GetImage();
                if (image == null || image.IsEmpty()) return image!;
                float min = 1, max = 0;
                for (int y = 1; y < 8; y++)
                    for (int x = 1; x < 12; x++)
                    {
                        float light = image.GetPixel(x * image.GetWidth() / 12, y * image.GetHeight() / 8).Luminance;
                        min = Math.Min(min, light);
                        max = Math.Max(max, light);
                    }
                if (max - min >= .09f) return image;
                image.Dispose();
                await tree.ToSignal(tree.CreateTimer(.1, true, false, true), SceneTreeTimer.SignalName.Timeout);
            } while (clock.Elapsed.TotalSeconds < 2);
            throw new InvalidDataException(T("此处仍在切换场景。", "The scene is still transitioning."));
        }
        finally
        {
            tree.Paused = paused;
            Engine.TimeScale = scale;
        }
    }

    private static void SaveImage(Image image, string directory, string filename, bool png)
    {
        if (image == null || image.IsEmpty())
            throw new IOException(T("无法读取游戏画面。", "Could not read the game frame."));
        string path = Path.Combine(directory, filename);
        string pending = path + ".partial";
        try
        {
            var error = png ? image.SavePng(pending) : image.SaveJpg(pending, 0.91f);
            if (error != Godot.Error.Ok) throw new IOException($"{T("截图保存失败", "Could not save frame")} ({error})");
            File.Move(pending, path, true);
        }
        finally { if (File.Exists(pending)) File.Delete(pending); }
    }

    private void Feedback(string text)
    {
        note.Text = text;
        note.TooltipText = text;
        note.Visible = !collapsed && text.Length > 0;
    }
}
