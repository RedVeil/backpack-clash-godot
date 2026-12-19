namespace BackpackClash.Simulation.Migration;

/// <summary>Locked reference metadata; port of <c>src/migration/reference.ts</c>.</summary>
public static class MigrationReference
{
    public const string FrozenReferenceCommit = "390d77e1672c2d4428c1c20a97e3fd40e81a805d";
    public const string ApprovedSourceCommit = "1fa0a0aecaf0298cac29ca2117be360e8c7ac3ec";
    public const string ApprovedImplementationCommit = "d84446fabb5cda6b9bdaa5e7d9869bba119ed322";
    public const string RulesVersion = "prototype-0.3";
    public const string CombatRules = "procedural-combat:full-map-v2-sand-movement-v3";
    public const string FullMapVersion = "full-map:v2";
    public const int ConfigSchemaVersion = 2;
    public const int SnapshotSchemaVersion = 3;
    public const string RngAlgorithm = Rng.RngAlgorithm.Mulberry32V1;
    public const int FixtureFormatVersion = 2;
}