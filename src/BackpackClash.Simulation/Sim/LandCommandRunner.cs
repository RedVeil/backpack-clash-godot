using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Terrain;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Sim;

public sealed record ClearTerrainCommand(int X, int Y);

public abstract record LandCommand;

public sealed record BuyTileLandCommand(int X, int Y, int ExpectedPrice) : LandCommand;

public sealed record ClearTerrainLandCommand(int X, int Y) : LandCommand;

public sealed record LandQuote(double? GoldDelta, IReadOnlyList<FootprintCell>? Footprint);

public abstract record LandCommandOutcome
{
    public sealed record Ok(RunState Run, LandQuote Quote) : LandCommandOutcome;
    public sealed record Fail(string Code, string Message, LandQuote Quote) : LandCommandOutcome;
}

public static class LandCommandRunner
{
    public static (string? Code, string? Message) LandParameterIssue(LandCommand command) => command switch
    {
        BuyTileLandCommand buy when buy.ExpectedPrice < 0 => ("invalid-price", "The expected price must be a non-negative integer."),
        _ when !TerritoryParcelGeometry.IsCoordinate(GetX(command)) || !TerritoryParcelGeometry.IsCoordinate(GetY(command))
            => ("invalid-coordinate", "Coordinates must be integers."),
        _ => (null, null),
    };

    private static int GetX(LandCommand command) => command switch
    {
        BuyTileLandCommand b => b.X,
        ClearTerrainLandCommand c => c.X,
        _ => 0,
    };

    private static int GetY(LandCommand command) => command switch
    {
        BuyTileLandCommand b => b.Y,
        ClearTerrainLandCommand c => c.Y,
        _ => 0,
    };

    public static LandCommandOutcome Run(RunState run, LandCommand command)
    {
        var proc = run.Prepared.Procedural;
        if (run.Config.Territory is not TerritoryConfig.Procedural)
            return Fail("not-procedural", "Land commands need procedural territory mode.", null, null);

        return command switch
        {
            BuyTileLandCommand buy => BuyTile(run, buy),
            ClearTerrainLandCommand clear => ClearTerrain(run, clear),
            _ => Fail("not-procedural", "That land command is not available.", null, null),
        };
    }

    private static LandCommandOutcome BuyTile(RunState run, BuyTileLandCommand command)
    {
        if (run.Config.IsBuildcraft) return PrototypeA.SectorLand.Buy(run, command);
        var pricing = run.Procedural.FullMap.Pricing;
        var quote = TileLand.LandPrice(run.City.Territory, pricing, run.FreeLandUnlocks);
        var footprint = new List<FootprintCell> { new(command.X, command.Y) };
        var landQuote = new LandQuote(-quote.Price, footprint);
        var outcome = TileLand.BuyTile(
            run.City.Territory, run.City.Gold, run.FreeLandUnlocks, pricing,
            new BuyTileCommand(command.X, command.Y, command.ExpectedPrice));
        return outcome switch
        {
            BuyTileOutcome.Ok ok => new LandCommandOutcome.Ok(
                run with
                {
                    City = run.City with { Gold = ok.Gold, Territory = ok.Territory },
                    FreeLandUnlocks = ok.FreeLandUnlocks,
                },
                landQuote),
            BuyTileOutcome.Fail fail => Fail(fail.Code, fail.Message, landQuote.GoldDelta, footprint),
            _ => Fail("invalid-config", "Unexpected buy tile outcome.", landQuote.GoldDelta, footprint),
        };
    }

    private static LandCommandOutcome ClearTerrain(RunState run, ClearTerrainLandCommand command)
    {
        var footprint = new List<FootprintCell> { new(command.X, command.Y) };
        var table = TerrainTableRuntime.FromConfig(run.Procedural);
        var index = TerritoryParcelGeometry.BuildOccupancyIndex(run.City.Territory);
        var cleared = TerrainClearing.ClearTerrain(run.City.Territory, command.X, command.Y, table, index);
        if (cleared is ClearingResult.Fail fail)
        {
            var code = fail.Code switch
            {
                ClearingRejectionCode.NotOwned => "not-owned",
                ClearingRejectionCode.NotClearable => "not-clearable",
                ClearingRejectionCode.InvalidCoordinate => "invalid-coordinate",
                _ => "invalid-config",
            };
            return Fail(code, fail.Message, null, footprint);
        }
        var ok = (ClearingResult.Ok)cleared;
        var landQuote = new LandQuote(-ok.Cost, footprint);
        if (run.City.Gold < ok.Cost)
            return Fail("insufficient-gold",
                $"Clearing costs {ok.Cost}; only {run.City.Gold} gold is available.", landQuote.GoldDelta, footprint);
        var legal = LandCheck.BuildingsStayLegal(run.City.Buildings, ok.Territory, run.Prepared, run.Config);
        if (legal is LegalityCheck.Fail conflict)
            return Fail("building-conflict", conflict.Message, landQuote.GoldDelta, footprint);
        return new LandCommandOutcome.Ok(
            run with
            {
                City = run.City with { Gold = run.City.Gold - ok.Cost, Territory = ok.Territory },
            },
            landQuote);
    }

    private static LandCommandOutcome Fail(
        string code,
        string message,
        double? goldDelta,
        IReadOnlyList<FootprintCell>? footprint) =>
        new LandCommandOutcome.Fail(code, message, new LandQuote(goldDelta, footprint));
}