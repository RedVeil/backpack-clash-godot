namespace BackpackClash.Simulation.Territory.Generate;

public enum TerritoryGenerationErrorCode
{
    InvalidParams,
    Unsatisfiable,
    AttemptsExhausted,
    InternalInvalid,
}

public sealed class TerritoryGenerationException : Exception
{
    public TerritoryGenerationErrorCode Code { get; }

    public TerritoryGenerationException(TerritoryGenerationErrorCode code, string message) : base(message) =>
        Code = code;
}