using BackpackClash.Simulation.Battlefield.Navigation;
using BackpackClash.Simulation.SandCombat;

namespace BackpackClash.Battlefield;

public interface IBattlefieldNavigationView
{
    int Width { get; }
    int Height { get; }
    NavigationMaskLayers Masks { get; }
    int MaskRevision { get; }
}

public sealed class PreviewNavigationView(BattlefieldPreviewSession session) : IBattlefieldNavigationView
{
    public int Width => session.Width;
    public int Height => session.Height;
    public NavigationMaskLayers Masks => session.Masks;
    public int MaskRevision => session.MaskManager.Revision;
}

public sealed class CombatNavigationView(BattlePlaybackSession session) : IBattlefieldNavigationView
{
    public int Width => session.Width;
    public int Height => session.Height;
    public NavigationMaskLayers Masks => session.Combat.LiveNavigationMasks;
    public int MaskRevision => session.Combat.LiveNavigationRevision;
}