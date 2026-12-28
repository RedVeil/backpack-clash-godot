using BackpackClash.Simulation.Config;

namespace BackpackClash.Simulation.SandCombat;

internal static class CombatRulesFeatures
{
    internal static bool Supported(string? combatRules) =>
        combatRules == BattlefieldRulesValidation.SandMovementCombatRulesV3 || SpawnProtectionAndDeferredProduction(combatRules);

    internal static bool SpawnProtectionAndDeferredProduction(string? combatRules) =>
        combatRules is BattlefieldRulesValidation.SandMovementCombatRulesV4 or BattlefieldRulesValidation.SandMovementCombatRulesV5 or PrototypeA.ClashRules.Version;

    internal static bool ReliableDeployment(string? combatRules) =>
        combatRules is BattlefieldRulesValidation.SandMovementCombatRulesV5 or PrototypeA.ClashRules.Version;
}