using BackpackClash.Simulation.Saves;
using Godot;

namespace BackpackClash.UI;

public enum RunMenuMode { Hidden, Start, Pause, SaveFailed }

/// <summary>Modal chrome, separate from the pausable map and playback UI.</summary>
public partial class RunMenu : CanvasLayer
{
    private readonly ColorRect _shade = new() { Color = new Color("10161ff5") };
    private readonly VBoxContainer _column = new() { CustomMinimumSize = new Vector2(370, 0) };
    private readonly Label _warning = new()
    {
        HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart,
        MouseFilter = Control.MouseFilterEnum.Ignore, MaxLinesVisible = 3,
    };
    public bool Open => _shade.Visible;
    public RunMenuMode Mode { get; private set; } = RunMenuMode.Start;
    public bool AtStart => Mode == RunMenuMode.Start;
    public event Action? NewRun;
    public event Action? Continue;
    public event Action? Resume;
    public event Action? Return;
    public event Action? Quit;
    public event Action? RetryLoad;

    public override void _Ready()
    {
        Layer = 20;
        AddChild(_shade);
        CityBuilderUiLayout.ApplyFullRect(_shade);
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _shade.AddChild(center);
        CityBuilderUiLayout.ApplyFullRect(center);
        var panel = new PanelContainer();
        var box = new StyleBoxFlat { BgColor = new Color("19222b"), BorderColor = new Color("596977") };
        box.SetBorderWidthAll(1);
        box.SetCornerRadiusAll(10);
        box.SetContentMarginAll(24);
        panel.AddThemeStyleboxOverride("panel", box);
        center.AddChild(panel);
        panel.AddChild(_column);
        _column.AddThemeConstantOverride("separation", 12);
        AddChild(_warning);
        _warning.AddThemeColorOverride("font_color", new Color("ffcd75"));
        _warning.AddThemeColorOverride("font_outline_color", Colors.Black);
        _warning.AddThemeConstantOverride("outline_size", 6);
        CityBuilderUiLayout.ApplyTopCenterInset(_warning, 65, new Vector2(720, 72));
    }

    public void Warn(string? message) => _warning.Text = message ?? "";

    public void Start(RunLoad load)
    {
        Mode = RunMenuMode.Start;
        Title("Backpack Clash");
        if (load.Run is { } run)
            Text($"Round {run.Settlement?.Round ?? run.Round}    •    {run.Wins} wins    •    {run.Losses} losses" +
                (run.Over ? "    •    Final" : ""));
        if (load.Message != null) Text(load.Message);
        Button("Continue Run", () => Continue?.Invoke(), load.Run == null);
        if (load.CanRetry) Button("Retry", () => RetryLoad?.Invoke());
        Button("New Run", () =>
        {
            if (!load.RequiresConfirmation) { NewRun?.Invoke(); return; }
            Title("Replace saved run?");
            Text("Starting a new run replaces your current save. Your opponent library will remain available.");
            Button("Replace run", () => NewRun?.Invoke());
            Button("Cancel", () => Start(load));
        });
        Button("Quit", () => Quit?.Invoke());
    }

    public void Pause(bool debug)
    {
        Mode = RunMenuMode.Pause;
        Title(debug ? "Debug map" : "Paused");
        Button("Resume", () => Resume?.Invoke());
        Button(debug ? "Discard debug map and return to menu" : "Save and return to menu", () => Return?.Invoke());
        Button("Quit to desktop", () => Quit?.Invoke());
    }

    public void Close()
    {
        _shade.Hide();
        Mode = RunMenuMode.Hidden;
    }

    public void ConfirmFailedSave(Action retry, Action proceedWithoutSaving, Action cancel)
    {
        Mode = RunMenuMode.SaveFailed;
        Title("Save failed");
        Text("Your progress since the last successful save could not be written. "
            + "Continuing will discard those changes and keep the last durable checkpoint on disk.");
        Button("Retry Save", retry);
        Button("Proceed Without Saving", proceedWithoutSaving);
        Button("Cancel", cancel);
    }

    private void Title(string text)
    {
        _shade.Show();
        foreach (var child in _column.GetChildren())
        {
            _column.RemoveChild(child);
            child.QueueFree();
        }
        var title = Text(text);
        title.AddThemeFontSizeOverride("font_size", 26);
        title.AddThemeColorOverride("font_color", new Color("ffcd75"));
    }

    private Label Text(string text)
    {
        var label = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart, MaxLinesVisible = 5 };
        _column.AddChild(label);
        return label;
    }

    private void Button(string text, Action action, bool disabled = false)
    {
        var button = new Button { Text = text, Disabled = disabled, CustomMinimumSize = new Vector2(0, 40) };
        button.Pressed += action;
        _column.AddChild(button);
    }
}
