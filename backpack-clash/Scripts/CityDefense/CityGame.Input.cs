using BackpackClash.Simulation.CityDefense;
using Godot;
using Cell = BackpackClash.Simulation.Geometry.GridCoord;
using Shapes = BackpackClash.Simulation.Kingdoms.Shapes;

namespace BackpackClash.CityDefense;

public partial class CityGame
{
    Cell Cursor => CellAt(Local(map));
    Cell Origin => new(Cursor.X - anchor.X, Cursor.Y - anchor.Y);
    string Footprint => movingFort >= 0 ? "xx" : shape ?? held!.Def.Shape;
    bool Equipment => held?.Def.Kind == Kind.Upgrade;
    void Cancel()
    {
        movingFort = -1; held = null; pending = null; shape = null; future = null; preview = null;
        pressed = false; anchor = default; turn = 0;
    }
    void Pick(Item? item, City? purchase = null, string? expansion = null)
    {
        Cancel(); notice = "";
        shape = expansion; held = item; pending = purchase ?? City;
        turn = held?.Turn ?? 0;
        if (!Equipment)
        {
            anchor = item?.Pos is { } pos && item.Cells.Contains(Cursor)
                ? new(Cursor.X - pos.X, Cursor.Y - pos.Y) : Shapes.Tiles(Footprint, turn)[0];
        }
        pressed = true; down = mouse;
        Preview();
    }
    void PickLand()
    {
        Pick(null, expansion: Terrain.Island);
        turn = City.Starting.Turn;
        var origin = City.Starting.Origin;
        anchor = Over(map) ? new(Cursor.X - origin.X, Cursor.Y - origin.Y) :
            Shapes.Tiles(Footprint, turn).MinBy(c => Terrain.Distance(c, new(3, 3)));
        Preview(); Redraw();
    }
    void Rotate()
    {
        if (!Holding || Equipment || movingFort >= 0) { Note("Pick up a building or terrain piece to rotate it."); return; }
        int bottom = Shapes.Tiles(Footprint, turn).Max(c => c.Y);
        anchor = new(bottom - anchor.Y, anchor.X);
        turn = (turn + 1) % 4;
        Preview(); Redraw();
    }
    void StoreHeld()
    {
        if (held != null) { Apply(pending!.Store(held.Id)); Note("In reserve. Drag back to activate."); }
        else Note("Pick up a building or upgrade to store it.");
    }
    void SellHeld()
    {
        if (held != null && City.Find(held.Id) != null)
        {
            int value = held.Sell; Apply(City.Sell(held.Id)); Note($"Sold for {value} gold.");
        }
        else Note("Select an owned item first.");
    }
    void Preview()
    {
        preview = null; future = null;
        if (!Holding || !Over(map)) return;
        preview = movingFort >= 0 ? City.Design(City.Starting.Move(movingFort, Origin)) :
            MovingLand ? City.Design(City.Starting with { Origin = Origin, Turn = turn }) :
            shape != null ? City.Expand(shape, Origin, turn) :
            Equipment ? pending!.Attach(held!.Id, City.At(Cursor)?.Id ?? 0) : pending!.Place(held!.Id, Origin, turn);
        if (preview.Next != null) future = new(preview.Next);
    }
    Item? InReserve()
    {
        if (!Planning || !Over(reserve)) return null;
        return stored.FirstOrDefault(e => e.Rect.HasPoint(Local(reserve))).Item;
    }
    Item? Inspect(out int side)
    {
        side = 0;
        if (!Over(map)) return null;
        var c = Cursor;
        if (c.X >= Terrain.RiverX) side = 1;
        return (side == 0 ? City : run.Rival.City).At(Terrain.World(side, c));
    }
    bool Socket(Item item, int side) => item.Def.Slot && Local(map).DistanceTo(Slot(item, side)) <= Math.Max(8, Tile.Y * .25f);
    void Drop()
    {
        if (Over(reserve) && held != null) StoreHeld();
        else if (Over(map))
        {
            Preview();
            if (preview?.Next != null) Apply(preview);
            else Note(preview?.Error ?? "Choose a raised plot.");
        }
        else Cancel();
    }
    void Press()
    {
        foreach (var (card, offer, piece) in cards)
        {
            if (!Over(card)) continue;
            if (offer == null) Pick(null, expansion: piece);
            else if (Local(card).X >= card.W - 34 && Local(card).Y < 34) Apply(City.Pin(offer.Item.Id));
            else
            {
                var buy = City.Buy(offer.Item.Id);
                if (buy.Next == null) Note(buy.Error);
                else Pick(offer.Item, buy.Next);
            }
            return;
        }
        if (Over(reserve))
        {
            if (City.Reserve.Count() > Capacity && Local(reserve).X > reserve.W - 44) { reservePage++; return; }
            if (Holding) StoreHeld();
            else if (InReserve() is { } item) Pick(item);
            return;
        }
        if (!Over(map)) return;
        if (Holding) { Drop(); return; }
        var site = Inspect(out int side);
        if (side != 0) return;
        if (City.CanDesign && site == null)
        {
            if (City.Land.Contains(Cursor)) { PickLand(); return; }
            for (int lane = 0; lane < 3; lane++)
            {
                var fort = City.Starting.Fort(lane);
                if (Cursor != fort && Cursor != City.Starting.Gate(lane)) continue;
                Cancel(); notice = "";
                movingFort = lane;
                anchor = new(Cursor.X - fort.X, 0);
                pressed = true; down = mouse;
                Preview(); return;
            }
        }
        if (site == null) return;
        Pick(Socket(site, side) && City.Gear(site.Id) is { } gear ? gear : site);
    }

    public override void _Input(InputEvent e)
    {
        if (root == null) return;
        if (e is InputEventKey { Pressed: true, Echo: false } key)
        {
            switch (key.Keycode)
            {
                case Key.Escape: Cancel(); notice = ""; break;
                case Key.F: Fit(); break;
                case Key.R when Planning: Rotate(); break;
                case Key.Z when key.CtrlPressed: Undo(); break;
                case Key.Delete when Planning: SellHeld(); break;
                case Key.S when Planning: StoreHeld(); break;
                case Key.Space: Pause(); break;
                case Key.Right: Speed(); break;
                case Key.Enter: if (Planning) Fight(); else if (!Playing) Continue(); break;
            }
        }
        if (e is InputEventMouse pointer) mouse = pointer.Position;
        if (e is InputEventMouseMotion motion)
        {
            if (panning) pan += motion.Relative / root.Scale;
            Preview();
        }
        if (e is InputEventMouseButton click)
        {
            switch (click.ButtonIndex)
            {
                case MouseButton.Middle: panning = click.Pressed && Over(map); break;
                case MouseButton.Right when click.Pressed: Cancel(); notice = ""; break;
                case MouseButton.WheelUp or MouseButton.WheelDown when click.Pressed && Over(map):
                    var offset = Local(map) - CenterOfMap;
                    float old = zoom;
                    zoom = Math.Clamp(zoom * (click.ButtonIndex == MouseButton.WheelUp ? 1.15f : 1 / 1.15f), .75f, 2.7f);
                    pan += offset * (1 - zoom / old);
                    Preview(); break;
                case MouseButton.Left when Planning:
                    if (click.Pressed) Press();
                    else if (pressed)
                    {
                        pressed = false;
                        if (down.DistanceTo(mouse) > 5) Drop();
                    }
                    break;
            }
        }
        Redraw();
    }
}
