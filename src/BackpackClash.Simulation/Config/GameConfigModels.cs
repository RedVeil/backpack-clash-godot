using System.Text.Json;

namespace BackpackClash.Simulation.Config;

/// <summary>Immutable validated configuration body. Property accessors read common scalars; full structure stays on <see cref="Body"/>.</summary>
public sealed class GameConfigRoot
{
    public JsonElement Body { get; }

    public GameConfigRoot(JsonElement body) => Body = body;

    public int Grid => Body.GetProperty("grid").GetInt32();
    public double StartGold => Body.GetProperty("startGold").GetDouble();
    public double Stipend => Body.GetProperty("stipend").GetDouble();
    public double ScarYield => Body.GetProperty("scarYield").GetDouble();
    public int WinsToEnd => Body.GetProperty("winsToEnd").GetInt32();
    public int LossesToEnd => Body.GetProperty("lossesToEnd").GetInt32();
    public int KeepOriginX => Body.GetProperty("keepOrigin").GetProperty("x").GetInt32();
    public int KeepOriginY => Body.GetProperty("keepOrigin").GetProperty("y").GetInt32();
    public double ShopMoveFeeFraction => Body.GetProperty("shop").GetProperty("moveFeeFraction").GetDouble();
    public int FightNeutralTiles => Body.GetProperty("fight").GetProperty("neutralTiles").GetInt32();
    public int FightTowerNeutralReach => Body.GetProperty("fight").GetProperty("towerNeutralReach").GetInt32();
    public bool HasTerritory => JsonPlainObject.HasProperty(Body, "territory");
}