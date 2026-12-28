using BackpackClash.Simulation.Siege;
using System.Globalization;

// Emit one CSV row per round. Each comparison starts from the same city and CPU.
// The opening-orders case leaves the shipped formation and grant untouched in round one.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
Console.WriteLine("scenario,seed,rival,attack_target,round,home_hp,enemy_hp,outcome,seconds," +
    "home_result,home_seconds,home_loss,home_keep_damage,home_raids,home_breaches,home_destroyed," +
    "enemy_result,enemy_seconds,enemy_loss,enemy_keep_damage,enemy_raids,enemy_breaches,enemy_destroyed");
foreach (bool mid in new[] { false, true })
foreach (int seed in Rules.Seeds)
foreach (var rival in Enum.GetValues<Rival>())
foreach (int split in new[] { 35, 60, 80, 100 })
{
    var settings = new Settings(seed, rival, Difficulty.Normal, mid);
    var game = new Campaign(settings);
    do
    {
        if (split != 60 || game.Round > 1)
            game.Edit(k => Scenarios.Plan(k, settings with { Opponent = Rival.Raiders }, game.Round, split));
        if (!game.Commit()) throw new InvalidOperationException("Illegal plan.");
        while (game.Phase == Phase.Battle) game.Step();
        Console.WriteLine($"{(mid ? "midgame" : "opening")},{seed},{rival},{split},{game.Round}," +
            $"{game.HomeLife},{game.AwayLife},{game.Outcome},{game.Tick / (double)Rules.TickRate:F1}," +
            $"{Describe(game.Home)},{Describe(game.Away)}");
    } while (game.Next());
}

static string Describe(Front front)
{
    var lost = string.Join('|', front.Events.Where(e => e.Destroyed).Select(e => e.Site.Kind));
    return $"{front.Result},{front.Tick / (double)Rules.TickRate:F1},{front.Loss},{front.KeepDamage}," +
        $"{front.Raids},{front.Breaches},{lost}";
}
