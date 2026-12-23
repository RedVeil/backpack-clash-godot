using BackpackClash.Simulation.Config;

namespace BackpackClash.Simulation.SandCombat;

internal static class CombatRulesFeatures
{
    internal static bool Supported(string? combatRules) =>
        combatRules is BattlefieldRulesValidation.SandMovementCombatRulesV3
            or BattlefieldRulesValidation.SandMovementCombatRulesV4;

    internal static bool SpawnProtectionAndDeferredProduction(string? combatRules) =>
        combatRules == BattlefieldRulesValidation.SandMovementCombatRulesV4;
}