using BackpackClash.Battlefield;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;
using Godot;

namespace BackpackClash.UI;

/// <summary>Debug only. Every launch goes through the preview sandbox, never CommitCity.</summary>
public partial class OpponentBrowser : ColorRect
{
    public void Open(SnapshotLibrary library, RunState run, string diagnostic, Action<PreparedBattle, bool> preview)
    {
        CityBuilderUiLayout.ApplyFullRect(this);
        Color = new Color("10161fdd");
        AddToGroup("map_ui");
        var panel = new PanelContainer();
        CityBuilderUiLayout.ApplyTopCenterInset(panel, 70, new Vector2(840, 540));
        AddChild(panel);
        var column = new VBoxContainer();
        panel.AddChild(column);
        var entries = library.Entries.OrderBy(e => e.Round).ThenBy(e => e.Origin)
            .ThenBy(e => e.RunId, StringComparer.Ordinal).ToArray();
        int players = entries.Count(e => e.Origin == SnapshotOrigin.Player);
        var rounds = entries.GroupBy(e => e.Round).ToArray();
        column.AddChild(new Label
        {
            Text = $"Opponent Library     {entries.Length} snapshots  •  {entries.DistinctBy(e => e.LayoutId).Count()} layouts" +
                $"  •  {players} player  •  {entries.Length - players} scripted",
        });
        column.AddChild(new Label { Text = string.Join("   ", rounds.Select(g => $"R{g.Key} ×{g.Count()}")),
            AutowrapMode = TextServer.AutowrapMode.WordSmart });
        var filters = new HBoxContainer();
        column.AddChild(filters);
        var round = Filter("All rounds", rounds.Select(g => $"Round {g.Key}"));
        var origin = Filter("All origins", ["Player", "Scripted"]);
        var status = Filter("All statuses", ["Compatible", "Incompatible", "Invalid"]);
        var rows = new ItemList { Name = "Snapshots", SizeFlagsVertical = SizeFlags.ExpandFill };
        column.AddChild(rows);
        var message = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, MaxLinesVisible = 3 };
        column.AddChild(message);
        ShowMessage(diagnostic + (library.LastError is null ? "" : $"\n{library.LastError}"));
        var actions = new HBoxContainer();
        column.AddChild(actions);
        var visible = new List<SnapshotOccurrence>();
        AddButton("Preview selected", Selected);
        foreach (var source in Enum.GetValues<OpponentSource>())
            AddButton($"Force {source}", () => Force(source));
        AddButton("Close", QueueFree);
        foreach (var filter in new[] { round, origin, status }) filter.ItemSelected += _ => Refresh();
        Refresh();

        OptionButton Filter(string title, IEnumerable<string> options)
        {
            var control = new OptionButton();
            control.AddItem(title);
            foreach (var item in options) control.AddItem(item);
            filters.AddChild(control);
            return control;
        }

        void AddButton(string title, Action action)
        {
            var button = new Button { Text = title };
            button.Pressed += action;
            actions.AddChild(button);
        }

        void ShowMessage(string text) => message.Text = message.TooltipText = text;

        void Refresh()
        {
            visible.Clear();
            rows.Clear();
            foreach (var e in entries)
            {
                var state = library.Status(e, run.Config).ToString();
                if (round.Selected > 0 && e.Round != rounds[round.Selected - 1].Key
                    || origin.Selected > 0 && e.Origin.ToString() != origin.Text
                    || status.Selected > 0 && state != status.Text) continue;
                visible.Add(e);
                var name = e.Origin == SnapshotOrigin.Scripted ? e.RunId : e.RunId[..8];
                rows.AddItem($"R{e.Round}   {e.Origin} {name}   •   {e.Wins}W {e.Losses}L   •   " +
                    $"{e.BuildingCount} buildings   •   {e.Gold} gold   •   {state}   •   {e.ContentId[..8]}");
            }
            if (visible.Count > 0) rows.Select(0);
        }

        void Selected()
        {
            if (rows.GetSelectedItems() is not [var index]) return;
            var e = visible[index];
            var city = library.Load(e, run.Config, run.Prepared);
            if (city is null)
            {
                ShowMessage($"{library.Status(e, run.Config)} snapshot. {library.LastError}");
                Refresh();
                return;
            }
            var source = e.Origin == SnapshotOrigin.Player ? OpponentSource.Recorded : OpponentSource.Scripted;
            Launch(MatchmakingContext.FromRun(run).Prepare(city, new(source, e.ContentId, "")));
        }

        void Force(OpponentSource source)
        {
            var match = new LocalOpponentProvider(library).Select(MatchmakingContext.FromRun(run), source);
            if (match.Info.Source != source)
                ShowMessage($"No eligible {source} opponent. {match.Info.Diagnostic}");
            else Launch(match);
        }

        void Launch(OpponentMatch match)
        {
            if (match.Result is BattlePreparationResult.Fail fail)
            {
                ShowMessage(BattlefieldPreviewSession.DescribeFailure(fail));
                return;
            }
            QueueFree();
            preview(((BattlePreparationResult.Ok)match.Result).Context, match.Info.Source == OpponentSource.Mirror);
        }
    }
}
