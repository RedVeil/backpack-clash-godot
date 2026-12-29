using BackpackClash.Simulation.Siege;
using Godot;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Siege;

public partial class CastleSiege
{
    private void MapControls()
    {
        if (!Founding)
        {
            Btn($"People  {_ledger.Population}/{_ledger.Capacity}     Jobs  {_ledger.Jobs}/{_ledger.Workforce}     Tax  +{_ledger.Tax}", 969, 563, 296, 27, Labor,
                _ledger.Jobs > _ledger.Workforce || _ledger.Unsupported > 0 ? Red : Green, false,
                Persistent ? $"Inspect workers • next income {_ledger.Income} gold • army {_ledger.Army}/{_ledger.Workforce}" : $"Inspect workers • {_ledger.Markets} active markets • next income {Budget}+{_ledger.Tax} points", 13);
        }
        Btn(_labels ? "Labels   L" : "Names   L", 16, 78, 90, 29, () => _labels = !_labels, Muted, _labels, "Toggle building names", 13);
        if (!Founding)
            Btn(_away ? "Landings" : "Posts", _away ? 216 : 277, 78, 88, 29, () =>
            {
                bool show = !ShowPosts;
                _brush = null;
                if (_layer == Layer.Defenders) _layer = Layer.Borders;
                _showPosts = show;
            }, Blue, ShowPosts, "Toggle our deployment overlay • selecting troops shows posts", 13);
        if (!_away)
        {
            Btn($"View   /   {_layer}   ›", 111, 78, 161, 29, () => _layer = (Layer)(((int)_layer + 1) % Enum.GetValues<Layer>().Length), Blue, false,
                "Cycle borders, expansion links, deposits, workers, damage, coverage, defenders and clear", 13);
            if (!Founding)
            {
                Btn("Keep", 16, 113, 90, 29, () => Focus(City.City[0].At.Offset(1, 1)), Blue, false, "Center your capital", 13);
                Btn("Expand", 16, 147, 90, 29, () => { PageTo(Page.Build); _build = Site.Outpost; _layer = Layer.Expansion; _shop = 1; }, Gold, false, Persistent ? "Outpost • 4 gold 3 wood • new discoveries lock purchases" : "Outpost • 4 points • discoveries lock purchases", 13);
                Btn("Scout", 16, 181, 90, 29, () => MapTo(true), Blue, false, "Inspect enemy intelligence and buy upgrades", 13);
            }
            if (!Founding)
            {
                Btn("Explore", 16, 215, 90, 29, () =>
                {
                    PageTo(Page.Build);
                    if (City.Intel == 0) { _shop = 1; _build = Site.Guild; Note("Build or connect a Scout guild first"); }
                    else _survey = true;
                }, Gold, _survey, $"Survey nearby fog with a guild • {SurveyCost}", 13);
                if (Persistent) Btn("Army", 16, 249, 90, 29, () => ArmyPage(_unit), Green, _page == Page.Army,
                    "Targets, manual recruitment and disbanding", 13);
            }
            if (_layer == Layer.Deposits || Founding)
            {
                Box(12, 507, 89, 108, C("102332dd"));
                string[] titles = ["Fertile", "Forest", "Iron", "Rock"];
                Color[] colors = [Gold, Green, Red, Muted];
                for (int i = 0; i < 4; i++) { Box(19, 516 + i * 26, 13, 13, colors[i]); Text(titles[i], 42, 513 + i * 26, 13, Pale); }
            }
            return;
        }

        int level = _game.Player.Intel;
        Btn($"Intel   {level}/5", 111, 78, 100, 29, () => _intel = !_intel, Gold, _intel, "Show or hide known borders and garrisons", 13);
        Box(16, 113, 193, 166, C("102332e1"));
        for (int i = 0; i <= 5; i++)
            Text($"{i}   {Reports[i]}", 24, 118 + i * 21, 12, i <= level ? Pale : Muted);
        var guild = _game.Player.City.FirstOrDefault(b => b.Kind == Site.Guild);
        if (level < 5)
            Btn(level == 0 ? (guild == null ? Persistent ? "Build guild  /  4G 3W" : "Build guild   /   4 pt" : "Reconnect guild") :
                Persistent ? $"Upgrade   /   {Treasury.IntelPrice(level+1).Describe(true)}" : $"Upgrade   /   {GuildCost[level + 1]} pt",
                23, 247, 178, 27, () =>
                {
                    if (level == 0)
                    {
                        MapTo(false);
                        if (guild != null) Inspect(guild, true);
                        else { PageTo(Page.Build); _shop = 1; _build = Site.Guild; Focus(City.City[0].At); }
                    }
                    else Change(k => k.Upgrade());
                }, Gold, false, level == 0 ? "Place a Scout guild at home" : $"Reveal {Reports[level + 1]} • clears undo history", 13, Founding || level > 0 && !_game.Player.CanUpgrade);
        else Text("Full defense revealed", 27, 248, 14, Green);
        Box(16, 502, 190, 126, C("102332e1"));
        Text("QUICK SPLIT   /   EDGE", 25, 508, 13, Blue);
        foreach (var edge in Enum.GetValues<Edge>())
            Btn(edge.ToString()[..1], 24 + 44 * (int)edge, 534, 41, 26, () => { _edge = edge; _multi = false; }, Blue, !_multi && edge == _edge, edge + " for the next quick split", 14);
        Btn("All edges", 24, 565, 174, 25, () => _multi = true, Blue, _multi, "Split the next attack across four edges", 13);
        Btn(_multi ? "Clear all edges" : $"Clear {_edge}", 24, 595, 174, 25, () =>
            Change(k => k with { Posts = k.Posts.RemoveAll(p => p.Attack && (_multi || Deployment.Side(p.At, k.Enemy) == _edge)) }), Pale, false, "Erase these attack positions", 13);
    }
}
