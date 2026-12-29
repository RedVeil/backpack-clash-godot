using BackpackClash.Simulation.Siege;
using Godot;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Siege;

public partial class CastleSiege
{
    private void TargetSlider(Product p, int y)
    {
        var stock = _game.Player.Stock!;
        int n = (stock.Auto ? stock.Targets : stock.Manual)[(int)p];
        int max = Math.Max(n, Math.Max(20, _game.Player.City.Where(b => b.Kind == p.Craft().Maker).Sum(b => b.Limit)
            + (stock.Auto ? stock.Held(p) : 0)));
        void Set(int v, bool drag = false)
        {
            if (v >= 0) Change(k => k.Aim(p,v),drag);
        }
        Text($"{(stock.Auto ? "Target" : "Order")}   {n}", 972, y + 4, 14, Pale);
        Btn("−", 1078, y, 27, 29, () => Set(n - 1));
        Btn("+", 1238, y, 27, 29, () => Set(n + 1));
        Bar(1116, y + 12, 111, 5, n / (float)max, Blue);
        DrawCircle(new(1116 + 111f * n / max, y + 14), 6, Gold);
        Area(1106, y, 130, 30, () =>
        {
            _slide = x => Set(Math.Clamp(Mathf.RoundToInt((x - 1116) / 111 * max), 0, max), true);
            _slide(_pointer.X);
        }, "Army-wide • reducing a target never removes a survivor");
    }

    private void Roster()
    {
        var stock = _game.Player.Stock!;
        int x = 969;
        foreach (var p in Troops)
        {
            Btn(p.ToString(),x,120,58,28, () => _unit = p, Blue, p == _unit, p.Craft().Maker.Title(), 12);
            x += 60;
        }
        var u = _unit;
        int n = _ledger.Recruits(u);
        Btn(stock.Auto ? "Auto refill   ON" : "Auto refill   OFF", 969,155,146,30, () => Change(k => k.Replenish(!stock.Auto)),
            Green,stock.Auto,"Off cancels automatic orders for all types. Enter manual orders for this round only.");
        Btn("Disband 1",1120,155,145,30, () => _overlay = Overlay.Disband,Red,false,"Review before releasing a survivor",14,stock.Held(u)==0);
        Text($"{stock.Held(u)} survivors   +{n} new    /    {_ledger.Room(u)} slots free",972,194,14,Pale);
        TargetSlider(u,220);
        Text(n == 0 ? "No spending on new recruits" : string.Join("  ", Treasury.RecruitCost(u,n).Select(c => $"{c.Cost} {c.Input}")),972,258,13,Gold);
        Text(_ledger.Missing.GetValueOrDefault(u,stock.Auto ? "Replaces losses up to this target." : "Manual order expires after this round."),972,282,13,
            _ledger.Missing.ContainsKey(u) ? Red : Muted);
        Text($"{u}   •   {u.Craft().Maker.Title()}   •   {Treasury.Pay(u,1)}G + {Needs(u)}",972,305,12,Pale,290);
        Text($"Army   {_ledger.Army}/{_ledger.Workforce}     •     {_ledger.Assigned(u,false)} home   {_ledger.Assigned(u,true)} away   {_ledger.Left(u)} left",972,329,13,Blue);
        Btn("Cancel order",969,356,145,32, () => Change(k => k.Aim(u,0)), Gold);
        Btn("Deploy",1119,356,145,32, () => { PageTo(Page.Deploy); _brush = u; }, Blue);
    }
}
