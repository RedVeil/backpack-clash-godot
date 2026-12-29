using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Simulation.Siege;

public sealed class NoOpponentException() : InvalidOperationException("No eligible opponent survived this group of sieges.");

/// <summary>Build an independent offline recording when no eligible player is available.
/// None of the live kingdom's economy, losses or defensive layout enter the simulation.</summary>
internal static class Matchmaking
{
    private static readonly Rival[] Styles = Enum.GetValues<Rival>();

    // Ten styles, nine rounds. A step coprime to ten visits every style once.
    private static Rival Style(Settings settings, int round)
    {
        int step = ((uint)settings.Seed % 4) switch { 0 => 1, 1 => 3, 2 => 7, _ => 9 };
        return Styles[((int)settings.Opponent + (round - 1) * step) % Styles.Length];
    }

    public static SiegeSnapshot Generate(Settings settings, int round, Kingdom player, PastOpponent[] past, int? batch = null)
    {
        // A maximum nine-round campaign always leaves two unused styles.
        var available = Enumerable.Range(0, Styles.Length)
            .Select(i => Style(settings, round + i))
            .Where(style => !past.Any(p => p.Style == style))
            .ToArray();
        bool NewWorld(int world) => world != player.Board.Seed && !past.Any(p => p.Seed == world);
        // Let the UI return to the saved results between groups if every
        // contender was eliminated. Headless callers search in one pass.
        const int groupSize = 8;
        int start = checked((batch ?? 0) * groupSize);
        int limit = batch == null ? 64 : checked(start + groupSize);
        for (int attempt = start; attempt < limit; attempt++)
        {
            // Keep the configured opening and map-swap experiment intact.
            int seed = unchecked(settings.Seed + (int)((uint)(round - 1) * 0x9E3779B9u + (uint)attempt * 0x85EBCA6Bu));
            var first = settings with { Seed = seed, Opponent = available[attempt % available.Length] };
            var second = settings with { Seed = seed ^ unchecked((int)0xA341316C), Opponent = available[(attempt + 1) % available.Length] };
            if (!NewWorld(Scenarios.Seed(first, true)) || !NewWorld(Scenarios.Seed(second, true))) continue;
            var snapshot = Qualify(first, second, round);
            if (snapshot == null) continue;
            try
            {
                Deployment.Apply(snapshot.Invasion, player.Board);
                Deployment.Apply(player.Posts.Where(p => p.Attack).Select(p => Landing.Encode(p, player.Enemy)), snapshot.Land.Board);
            }
            catch (InvalidDataException) { continue; }
            return snapshot;
        }
        throw new NoOpponentException();
    }

    private static SiegeSnapshot? Qualify(Settings first, Settings second, int round)
    {
        var land = Scenarios.Start(first, true);
        if (round == 1) return Freeze(land, first);
        var partner = Scenarios.Start(second, true);
        bool bothEligible = true;
        for (int prior = 1; prior < round; prior++)
        {
            var home = Defend(land, partner, prior);
            var away = Defend(partner, land, prior);
            int tick = 0;
            while (RoundResult.Resolve(home, away, tick).Verdict == Verdict.Pending)
            {
                home.Step();
                away.Step();
                tick++;
            }

            // Both candidates have played every siege. If the first one falls,
            // keep the survivor and its own army rather than restarting the run.
            if (land.Life <= home.Loss)
            {
                if (!bothEligible || partner.Life <= away.Loss) return null;
                (land, partner) = (partner, land);
                (home, away) = (away, home);
                (first, second) = (second, first);
            }
            land = Scenarios.Plan(Scenarios.Renew(land, home, land.Life - home.Loss, away), first, prior + 1);
            if (prior + 1 == round) break;
            if (partner.Life > away.Loss)
                partner = Scenarios.Plan(Scenarios.Renew(partner, away, partner.Life - away.Loss, home), second, prior + 1);
            else
            {
                // A replacement sparring partner has no battle history and
                // can never qualify as the player's opponent.
                bothEligible = false;
                second = first with
                {
                    Seed = unchecked(first.Seed ^ (int)(0xA341316Cu * (uint)(prior + 1))),
                    Opponent = Style(first, prior + 2)
                };
                partner = Scenarios.Start(second, true);
                for (int i = 2; i <= prior + 1; i++)
                    partner = Scenarios.Plan(Scenarios.Renew(partner), second, i);
            }
        }
        return Freeze(land, first);

        SiegeSnapshot Freeze(Kingdom kingdom, Settings source) =>
            SiegeSnapshot.Freeze(kingdom, round, source.Season(round)) with { Style = source.Opponent };
    }

    private static Front Defend(Kingdom defender, Kingdom attacker, int round)
    {
        var orders = attacker.Posts.Where(p => p.Attack).Select(p => Landing.Encode(p, attacker.Enemy));
        var incoming = Deployment.Apply(orders, defender.Board);
        return new Front(defender, attacker with { Posts = incoming.Orders }, round);
    }
}
