using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.PrototypeA;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Territory;
using Godot;

namespace BackpackClash.Clash;

public partial class ClashGame
{
    private bool _labels = true;
    private CityReadout _layout = null!;
    private IReadOnlyList<DeploymentWarning> _warnings = [];
    private string? _selected, _tool;
    private int _rotation, _scroll, _maxScroll;
    private PlacedBuilding? Selected => _selected == null ? null : _layout.Buildings.GetValueOrDefault(_selected)?.Site;
    private FullMap Map => Run.City.Territory.Map!;
    private LandPriceQuote Price => TileLand.LandPrice(Run.City.Territory, Run.Procedural.FullMap.Pricing, Run.FreeLandUnlocks);
    private sealed record Proposal(GameplayCommand Command, CommandPreview Quote, RunState? State,
        CityReadout? Layout, int Land, int Credits, string? Caution);
    private Proposal? _preview;
    private string? _shopHover;
    private void RefreshCity()
    {
        _layout = new(Run);
        _warnings = DeploymentPreview.Inspect(Run);
        _preview = null;
    }

    private void Cancel()
    {
        _selected = _tool = null;
        _held = null;
        _press = null;
        _message = "";
        _warning = false;
        _rotation = _scroll = 0;
        _preview = null;
    }

    private void Rotate()
    {
        if (_tool == null) MoveSelected();
        if (_tool != null) _rotation = (_rotation + 1) % 4;
    }

    private void MoveSelected()
    {
        if (Selected is not { } b || b.Kind == "keep") return;
        _gear = false;
        _held = null;
        _rotation = b.Rot;
        _tool = "move";
        _message = "";
    }

    private GameplayCommand? BoardCommand()
    {
        if (!Board.HasPoint(_mouse) || _tool == null) return null;
        var (x, y) = Cursor();
        if (_tool == "buy") return new GameplayBuyTileCommand(x, y, Price.Price);
        if (_tool == "clear") return new GameplayClearTerrainCommand(x, y);
        string kind = _tool == "move" ? Selected!.Kind : _tool;
        var turned = FootprintGeometry.RotateFootprint(_config.Buildings[kind].Footprint, _rotation);
        x -= (turned.W - 1) / 2;
        y -= (turned.H - 1) / 2;
        return _tool == "move" ? new MoveBuildingCommand(_selected!, x, y, _rotation)
            : new PlaceBuildingCommand(kind, x, y, _rotation);
    }

    private Proposal Preview(GameplayCommand cmd)
    {
        if (_preview?.Command == cmd) return _preview;
        var result = GameplayCommands.Execute(Run, cmd);
        var next = (result as CommandResult.Success)?.Run;
        var quote = result is CommandResult.Success ok ? ok.Preview : ((CommandResult.Rejection)result).Preview;
        int land = 0, credits = 0;
        if (next != null && cmd is GameplayBuyTileCommand)
        {
            land = 1;
            credits = Run.FreeLandUnlocks - next.FreeLandUnlocks;
        }
        if (cmd is PlaceBuildingCommand or MoveBuildingCommand && next == null && quote.Code is "not-owned" or "output-out-of-bounds" or "needs-clearing")
        {
            next = CityPlan.AcquireAndBuild(Run, cmd);
            if (next != null)
            {
                land = (next.City.Territory.Map!.Acquired - Map.Acquired) / 9;
                credits = Run.FreeLandUnlocks - next.FreeLandUnlocks;
                quote = quote with { Legal = true, Code = null, Message = null, GoldDelta = next.City.Gold - Run.City.Gold };
            }
        }
        var caution = quote.OutputWarning?.Message;
        if (next != null && cmd is PlaceBuildingCommand or MoveBuildingCommand)
            caution ??= DeploymentPreview.Inspect(next).FirstOrDefault(w => w.Risk is DeploymentRisk.Blocked or DeploymentRisk.Sealed)?.Message;
        _scroll = 0;
        var display = next;
        // Allow comparison even if the purchase is unaffordable. Only the original
        // validated state may be committed by Apply.
        if (next == null && quote.Code is "insufficient-gold" or "gear" && cmd is UpgradeBuildingCommand or AdvanceSite)
        {
            var funded = Run with { City = Run.City with { Gold = 500 } };
            display = (GameplayCommands.Execute(funded, cmd) as CommandResult.Success)?.Run;
        }
        return _preview = new(cmd, quote, next, display == null ? null : new CityReadout(display), land, credits, caution);
    }

    private void BoardClick()
    {
        if (_held != null) { Drop(); return; }
        if (BoardCommand() is { } cmd) { Apply(cmd); return; }
        Cancel();
        var (x, y) = Cursor();
        _selected = PlacementRuntime.BuildingAt(Run.City.Buildings, x, y)?.Id;
    }

    private void Apply(GameplayCommand cmd)
    {
        var p = Preview(cmd);
        if (p.State == null) { _message = p.Quote.Message!; return; }
        if (ReferenceEquals(p.State, Run)) { Cancel(); return; }
        _undo.Push(Run);
        _builder.ResetRun(p.State);
        _rounds.Flush();
        var keep = cmd is GameplayBuyTileCommand or GameplayClearTerrainCommand ? _tool : null;
        string? previous = _selected;
        Cancel();
        _selected = cmd is SellBuildingCommand ? null : p.Quote.BuildingId ?? (cmd is GearCommand ? previous : null);
        _tool = keep;
        RefreshCity();
    }

    private void Undo()
    {
        Cancel();
        if (!_undo.TryPop(out var previous)) return;
        _builder.ResetRun(previous);
        _rounds.Flush();
        RefreshCity();
    }

    private void DrawPlanning()
    {
        _shopHover = null;
        var cmd = BoardCommand();
        if (_gear) cmd = GearPreview();
        else if (_tool == null && Selected is { } b) cmd = InspectControls(b, false);
        var preview = cmd == null ? null : Preview(cmd);
        DrawBoard(preview);
        Box(0, 0, 1280, 64, Ink);
        Box(0, 0, 6, 64, Gold);
        var player = Kit.Army!;
        var leader = Armies.Leader(player.Commander);
        var rival = _match.Enemy!;
        Text($"{player.Race}  /  {leader.Name}", 18, 27, 17, Livery(player.Race), 206);
        Text($"Seed {_match.Seed}   ·   {_match.Difficulty}   ·   Info", 21, 49, 13, Muted);
        Text($"Round {Run.Round}", 238, 39, 20);
        for (int i = 0; i < 5; i++)
        {
            Poly(i < Run.Wins ? Mint : Edge, Diamond(new(352 + i * 17, 22), 8));
            Poly(i < Run.Losses ? Red : Edge, Diamond(new(352 + i * 17, 43), 8));
        }
        Text("W", 434, 27, 13, Mint);
        Text("L", 434, 48, 13, Red);
        var food = preview?.Layout?.Food.Summary ?? _layout.Food.Summary;
        Text($"{Run.City.Gold:0} gold", 468, 28, 20, Gold);
        var income = (preview?.Layout ?? _layout).Buildings.Values.Where(b => b.GoldPulse > 0).Sum(b => b.GoldPulse / b.WaveSeconds);
        Text($"+{income:0.##}g / sec", 468, 49, 13, Muted);
        Text($"{Run.FreeLandUnlocks} sector credits", 608, 39, 17, Blue);
        Text($"Food   {food.Allocated:0.#} / {food.Demand:0.#}", 780, 29, 18, food.Unsatisfied > 1e-6 ? Red : Mint);
        Text($"{food.Available:0.#} capacity  ·  " + (food.Unsatisfied > .01 ? $"{food.Unsatisfied:0.#} short" :
            preview?.Layout != null ? "after edit" : "local supply"), 780, 49, 13, Muted, 189);
        Text($"vs {rival.Race}  /  {Armies.Leader(rival.Commander).Name}", 984, 29, 16, Red, 189);
        Text($"{Strategy(_match.Rival)}   ·   Hover for traits", 984, 49, 13, Muted);
        Button("Menu", 1182, 14, 80, 36, Menu);

        Box(0, 64, 227, 589, Ink);
        Button("Build", 12, 72, 90, 34, () => TabMode(false), !_gear);
        Button($"Gear  {Kit.Items.Length}" + (Kit.Gifts.Length > 0 ? "  +1" : ""), 108, 72, 106, 34, () => TabMode(true), _gear);
        if (_gear) DrawGear(preview);
        else { DrawShop(); DrawInspector(preview); }
        Box(0, 653, 1280, 67, Ink);
        Button("Undo", 15, 666, 90, 40, Undo);
        Button("Fit   F", 117, 666, 91, 40, Frame);
        Text(_gear ? "Click or drag to equip    ·    Right click cancels    ·    G   Build    ·    L   Labels    ·    Wheel   Zoom" : "G   Gear     L   Labels     R   Rotate     M   Move     Right click   Cancel     Wheel   Zoom     Middle drag   Pan", 241, 691, 15, Muted, 716);
        Button(_warning ? "Commit anyway" : "Fight   ›", 989, 663, 274, 46, Fight, primary: true, size: 20);
        Box(242, 77, 212, 31, Ink);
        Center("ENEMY KEEP     ↘    +X", 246, 98, 204, 14, Gold);
        var tile = FullMapRuntime.MapTileAt(Map, Cursor());
        if (Board.HasPoint(_mouse) && tile is { } t)
        {
            var detail = t.Terrain == "fertile" ? "Fertile  ·  bonus food" : t.Terrain;
            Box(720, 77, 238, 31, Ink);
            Center($"{t.X}, {t.Y}   /   {detail}   /   {t.State}", 724, 98, 230, 14);
        }
        if (preview is { Quote.Legal: false }) Notice(preview.Quote.Message!, Red);
        else if (preview?.Caution != null) Notice($"{Math.Abs(preview.Quote.GoldDelta ?? 0):0} gold    /    {preview.Caution}", Red);
        else if (cmd is AssignItem { Site: null })
            Notice("Release or click to return this item to your bag", Mint);
        else if (cmd is AssignItem)
            Notice("Release or click to equip    /    Reassign for free during planning", Mint);
        else if (preview?.Quote.GoldDelta is double cost)
        {
            string extra = preview.Land > 0 ? $"   ·   sectors +{preview.Land}   ·   credits used {preview.Credits}" : "";
            Notice($"{(cost > 0 ? "Refund" : "Total")}   {Math.Abs(cost):0} gold{extra}    /    Click to confirm", Gold);
        }
        else if (_message.Length > 0) Notice(_message, Red);
        else if (_warnings.Count > 0) Notice($"{_warnings[0].BuildingId}   ·   {_warnings[0].Message}", Gold);
        else if (food.Unsatisfied > 1e-6) Notice("Shortfall   ·   Move food closer or prioritize a producer.", Red);
        if (_mouse.Y < 64 && (_mouse.X < 228 || _mouse.X is > 974 and < 1175))
            DrawTraits(_mouse.X < 228 ? leader : Armies.Leader(rival.Commander));
    }

    private void DrawTraits(Leader detail)
    {
        Box(247, 76, 700, 148, Ink, Livery(detail.Race));
        Text($"{detail.Race}   /   {detail.Name}", 265, 105, 18, Livery(detail.Race));
        Wrap(detail.Perk, 265, 133, 662);
        Text(detail.Cost, 265, 181, 15, Red, 660);
        Text("Exclusive    " + string.Join("   ·   ", detail.Unlocks.Select(k => _config.Buildings[k].Label)), 265, 207, 15, Gold);
    }

    private void DrawShop()
    {
        int row = 0;
        foreach (var kind in Run.Shop.Kinds)
        {
            var spec = _config.Buildings[kind];
            int y = 113 + row++ * 25;
            if (Button("", 14, y, 199, 24, () => { Cancel(); _tool = kind; }, kind == _tool)) _shopHover = kind;
            Icon(kind, new(36, y + 17), 0.30f, Mint);
            Text(spec.Label, 60, y + 18, 14, Accent(kind), 119);
            var price = Armies.Price(_config, Run.City, kind);
            Text($"{price}", 180, y + 18, 14, price <= Run.City.Gold ? Gold : Red);
        }
        Button($"Sector  {Price.Price}g", 14, 579, 116, 36, () => { Cancel(); _tool = "buy"; }, _tool == "buy");
        Button("Clear", 136, 579, 77, 36, () => { Cancel(); _tool = "clear"; }, _tool == "clear");
        Text($"Price rises in {Price.Remaining / 9} sectors", 17, 638, 14, Muted);
    }

    private void DrawBoard(Proposal? proposal)
    {
        bool buying = _tool == "buy";
        var focus = proposal?.Quote.BuildingId ?? _selected;
        var view = proposal?.Layout ?? _layout;
        var site = focus == null ? null : view.Buildings.GetValueOrDefault(focus)?.Site ?? Selected;
        if (proposal is { State: null } && _tool != null) site = null;
        foreach (var tile in FullMapRuntime.MapTiles(Map))
        {
            var cell = new GridCoord(tile.X, tile.Y);
            var p = At(cell);
            if (!Board.Grow(75).HasPoint(p)) continue;
            bool edge = buying && SectorLand.Frontier(Map, SectorLand.Anchor(cell.X, cell.Y));
            Tile(cell, tile.Terrain, tile.State == MapTileStateKind.Owned, false, edge);

            if (tile.State != MapTileStateKind.Owned) continue;
            var corners = Diamond(p, _size);
            for (int i = 0; i < 4; i++)
            {
                var (dx, dy) = FootprintGeometry.FacingDelta(i);
                if (FullMapRuntime.MapTileAt(Map, new(cell.X + dx, cell.Y + dy))?.State != MapTileStateKind.Owned)
                    DrawLine(corners[(i + 1) % 4], corners[(i + 2) % 4], Gold, 2, true);
            }
        }

        for (int x = 0; x < Map.Width; x += 3)
        for (int y = 0; y < Map.Height; y += 3)
        {
            var border = Diamond(At(x + 1, y + 1), _size * 3);
            bool edge = buying && SectorLand.Frontier(Map, new(x, y));
            DrawPolyline([.. border, border[0]], edge ? Blue : new Color(Paper, .17f), edge ? 2 : 1, true);
        }
        var connected = new HashSet<string>();
        foreach (var link in view.Support.Links)
        {
            if (link.Source == link.Target) continue;
            if (link.Source == focus) connected.Add(link.Target);
            if (link.Target == focus) connected.Add(link.Source);
        }
        foreach (var t in view.Food.Transfers.Where(t => t.Amount > 1e-6))
        {
            if (t.Link.Producer == focus) connected.Add(t.Link.Consumer);
            if (t.Link.Consumer == focus) connected.Add(t.Link.Producer);
        }
        var positions = new Dictionary<string, Vector2>();
        foreach (var readout in view.Buildings.Values)
        {
            var b = readout.Site;
            var accent = Accent(b.Kind);
            if (b.Id == focus) accent = Gold;
            else if (connected.Contains(b.Id)) accent = Mint;
            bool eligible = Held != null && Compatible(b, Held.Kind);
            if (Held != null) accent = eligible ? Mint : Edge;
            foreach (var cell in b.Cells)
            {
                var p = At(cell.X, cell.Y);
                Poly(accent.Darkened(0.52f), Diamond(p, _size));
                Poly(accent.Darkened(0.35f), Diamond(p, _size - 1));
                if (eligible || b.Id == focus || connected.Contains(b.Id)) Mark(p, accent, eligible ? 2.5f : 1.5f);
            }
            positions[b.Id] = At(b.Cells.Average(c => c.X), b.Cells.Average(c => c.Y));
            if (_config.Buildings[b.Kind].IsMilitary && BuildingFacing.ResolvedOutput(b, _config) is { } exit)
                Exit(At(exit.Cell.X, exit.Cell.Y), exit.Facing, _warnings.Any(w => w.BuildingId == b.Id) && proposal == null ? Red : Mint);
        }
        // Draw tile overlays below miniatures and labels. Keep affected occupied cells visible.
        if (site != null)
            foreach (var c in SupportMap.Area(_config, site, Map.Width, Map.Height, proposal?.State?.City.Kit ?? Kit)) Mark(At(c), Gold, 1);
        if (site != null && SupportMap.Family(_config, site.Kind) is "mine" or "hunter")
        {
            var terrain = proposal?.State?.City.Territory.Map ?? Map;
            foreach (var c in SupportMap.TerrainArea(_config, site, terrain))
                if (FullMapRuntime.MapTileAt(terrain, c) is { State: MapTileStateKind.Owned } tile &&
                    (SupportMap.Family(_config, site.Kind) == "hunter" ? tile.Terrain is "forest" or "grass" or "fertile" &&
                        PlacementRuntime.BuildingAt(proposal?.State?.City.Buildings ?? Run.City.Buildings, c.X, c.Y) == null
                        : tile.Terrain is "mineral" or "rock"))
                    Mark(At(c), Mint, 2);
        }
        if (proposal?.Quote.Footprint is { } cells)
        {
            var color = !proposal.Quote.Legal ? Red : proposal.Caution != null || proposal.Land > 0 ? Gold : Mint;
            foreach (var c in cells) Mark(At(c.X, c.Y), color, 2);
            if (!proposal.Quote.Legal && proposal.Quote.Output is { } output) Mark(At(output.X, output.Y), Red, 3);
        }
        else if (Board.HasPoint(_mouse)) Mark(At(Cursor()), Paper);
        if (proposal is { Land: > 0, State: { } state } && proposal.Command is not GameplayBuyTileCommand)
        {
            var nextMap = state.City.Territory.Map!;
            for (int x = 0; x < Map.Width; x += 3)
            for (int y = 0; y < Map.Height; y += 3)
            {
                int i = y * Map.Width + x;
                if (Map.Ownership[i] == nextMap.Ownership[i]) continue;
                var claim = Diamond(At(x + 1, y + 1), _size * 3);
                DrawPolyline([.. claim, claim[0]], Gold, 3, true);
            }
        }
        if (site != null && positions.TryGetValue(site.Id, out var from))
            foreach (string target in connected)
            {
                DrawLine(from, positions[target], Ink, 5, true);
                DrawLine(from, positions[target], Gold, 2, true);
            }
        var labels = new List<(string Text, Vector2 At, Color Color)>();
        foreach (var pair in positions.OrderBy(p => p.Value.Y))
        {
            var readout = view.Buildings[pair.Key];
            var b = readout.Site;
            var pos = pair.Value;
            Icon(b.Kind, pos, _size / (b.Kind == "keep" ? 27f : Armies.Wall(b.Kind) ? 34f : 39f), Mint);
            var shownKit = proposal?.State?.City.Kit ?? Kit;
            if (Equipment.Eligible(b.Kind))
            {
                int n = shownKit.Slots(_config, b);
                for (int slot = 0; slot < n; slot++)
                {
                    var dot = pos + new Vector2((slot - (n - 1) / 2f) * 9, -_size * 1.55f);
                    DrawCircle(dot, 5, Ink);
                    DrawCircle(dot, 3.2f, shownKit.At(b.Id, slot) == null ? Edge : Gold);
                }
            }
            if (!_labels || _size < 19 || Armies.Wall(b.Kind)) continue;
            var label = _config.Buildings[b.Kind].Label;
            if (shownKit.Level(b.Id) > 1) label += shownKit.Level(b.Id) == 3 ? " III" : " II";
            if (readout.Consumer != null)
                label += double.IsInfinity(readout.WaveSeconds) ? "  idle" : $"  {readout.Bonus.Wave}× {Wave(readout)}";
            if (b.Scarred) label = "! " + label;
            var col = b.Scarred || readout.Consumer?.Unsatisfied > 1e-6 ? Red : b.Id == focus ? Gold : Paper;
            var at = pos + new Vector2(0, _size * 0.71f);
            while (labels.Any(l => Math.Abs(l.At.X - at.X) < 165 && Math.Abs(l.At.Y - at.Y) < 20))
                at.Y += 21;
            labels.Add((label, at, col));
        }
        foreach (var label in labels) Tag(label.Text, label.At, label.Color);
    }

    private void Exit(Vector2 p, int facing, Color color)
    {
        var (dx, dy) = FootprintGeometry.FacingDelta(facing);
        var v = new Vector2(dx - dy, (dx + dy) * 0.5f).Normalized() * (_size * 0.41f);
        var n = v.Orthogonal() * 0.5f;
        Poly(Ink, Diamond(p, _size * 0.94f));
        DrawLine(p - v, p + v * 0.6f, color, _size / 7f, true);
        Poly(color, p + v, p + n - v * 0.1f, p - n - v * 0.1f);
    }

    private void Tag(string label, Vector2 p, Color color)
    {
        float w = ThemeDB.FallbackFont.GetStringSize(label, fontSize: 13).X + 14;
        Box(p.X - w / 2, p.Y - 10, w, 20, Ink);
        Center(label, p.X - w / 2, p.Y + 4, w, 13, color);
    }
}
