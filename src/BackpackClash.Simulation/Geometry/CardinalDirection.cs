namespace BackpackClash.Simulation.Geometry;

/// <summary>
/// 0 = east, 1 = south, 2 = west, 3 = north. Matches TypeScript <c>Facing</c>.
/// </summary>
public enum CardinalDirection : byte
{
    East = 0,
    South = 1,
    West = 2,
    North = 3,
}

public static class CardinalDirectionMath
{
    public static readonly (int Dx, int Dy)[] FaceDelta =
    [
        (1, 0),
        (0, 1),
        (-1, 0),
        (0, -1),
    ];

    public static CardinalDirection Next(CardinalDirection facing) =>
        (CardinalDirection)(((int)facing + 1) % 4);

    public static string Label(CardinalDirection facing) => facing switch
    {
        CardinalDirection.East => "east",
        CardinalDirection.South => "south",
        CardinalDirection.West => "west",
        _ => "north",
    };
}