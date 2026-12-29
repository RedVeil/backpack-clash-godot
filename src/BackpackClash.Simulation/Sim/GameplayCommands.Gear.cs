using BackpackClash.Simulation.PrototypeA;

namespace BackpackClash.Simulation.Sim;

public abstract record GearCommand : GameplayCommand;
public sealed record AdvanceSite(string Site) : GearCommand;
public sealed record LevelSite(string Site) : GearCommand;
public sealed record AssignItem(int ItemId, string? Site, int Slot = 0) : GearCommand;
public sealed record TakeItem(int Index, Gear Expected, bool Free = false) : GearCommand;
public sealed record HoldOffer(int Index, Gear Expected) : GearCommand;
public sealed record RollOffers : GearCommand;

public static partial class GameplayCommands
{
    private static CommandPreview EvaluateGear(RunState run, GearCommand command, out CityState? next)
    {
        next = null;
        if (BuildClosed(run) is { } closed) return closed;
        var city = run.City;
        if (!run.Config.IsBuildcraft || city.Kit is not { } kit)
            return Rejection("variant", "Equipment needs the A2 rules.", new());
        string? target = null;
        int cost = 0;
        CommandPreview Error(string reason) => Rejection("gear", reason, new() { BuildingId = target });
        Offer? OfferAt(int index) => index >= 0 && index < kit.Offers.Length ? kit.Offers[index] : null;
        switch (command)
        {
            case AdvanceSite advance:
                target = advance.Site;
                if (kit.Army == null || kit.Level(target) != 2 || FindBuilding(run, target) is not { } siteII ||
                    run.Config.Buildings[siteII.Kind].UpgradeOf == null)
                    return Error("Choose a branch before advancing once to III.");
                cost = Armies.AdvanceCost(run.Config.Buildings[siteII.Kind], kit.Army.Commander);
                kit = kit with { Levels = kit.Levels.RemoveAll(x => x.Id == target).Add(new(target, 3)) };
                break;
            case LevelSite l:
                if (run.Config.IsArmies) return Error("Specialize and advance to III for a second slot.");
                target = l.Site;
                if (FindBuilding(run, l.Site) is not { } b || !Equipment.Eligible(b.Kind))
                    return Error("This site cannot hold equipment.");
                int level = kit.Level(l.Site);
                if (level >= 3) return Error("Three slots already open.");
                if (level >= Equipment.SlotLimit(run.Config, b.Kind))
                    return Error("No more distinct items fit this site.");
                cost = Equipment.LevelPrice(level);
                kit = kit with { Levels = kit.Levels.RemoveAll(x => x.Id == l.Site).Add(new(l.Site, level + 1)) };
                break;
            case AssignItem a:
                var item = kit.Items.FirstOrDefault(i => i.Id == a.ItemId);
                if (item == null) return Error("Unknown item.");
                target = a.Site ?? item.Site;
                var items = kit.Items;
                if (a.Site != null)
                {
                    if (FindBuilding(run, a.Site) is not { } site || !Equipment.FitsSite(run.Config, site.Kind, item.Kind))
                        return Error($"Requires {Equipment.Spec(item.Kind).Fits}.");
                    if (a.Slot < 0 || a.Slot >= kit.Slots(run.Config, site)) return Error("Level up to unlock this slot.");
                    if (kit.On(a.Site).Any(i => i.Kind == item.Kind && i.Id != item.Id))
                        return Error("One copy of each item per site.");
                    if (kit.At(a.Site, a.Slot) is { } prior && prior.Id != item.Id)
                    {
                        // Exchange equipped items when both directions are legal. Otherwise stow the old item.
                        bool swap = item.Site != null && Equipment.FitsSite(run.Config,
                            FindBuilding(run, item.Site)!.Kind, prior.Kind) &&
                            !kit.On(item.Site).Any(i => i.Kind == prior.Kind && i.Id != prior.Id);
                        items = items.Replace(prior, prior with { Site = swap ? item.Site : null, Slot = swap ? item.Slot : 0 });
                    }
                }
                kit = kit with { Items = items.Replace(item, item with { Site = a.Site, Slot = a.Site == null ? 0 : a.Slot }) };
                break;
            case TakeItem pick:
                if (pick.Free)
                {
                    if (pick.Index < 0 || pick.Index >= kit.Gifts.Length || kit.Gifts[pick.Index] != pick.Expected)
                        return Error("That free choice is no longer available.");
                    kit = kit with { Gifts = [] };
                }
                else
                {
                    if (OfferAt(pick.Index)?.Kind != pick.Expected) return Error("That offer changed.");
                    cost = Equipment.Spec(pick.Expected).Price;
                    kit = kit with { Offers = kit.Offers.SetItem(pick.Index, null) };
                }
                kit = kit with { Items = kit.Items.Add(new(kit.Items.Length + 1, pick.Expected)) };
                break;
            case HoldOffer hold:
                if (OfferAt(hold.Index) is not { } offer || offer.Kind != hold.Expected) return Error("That offer changed.");
                kit = kit with { Offers = kit.Offers.SetItem(hold.Index, offer with { Held = !offer.Held }) };
                break;
            case RollOffers:
                if (kit.Offers.All(o => o?.Held == true)) return Error("Unpin an offer first.");
                cost = Equipment.RerollCost;
                kit = kit.Deal(run.Config, city, run.Round, true);
                break;
            default:
                return Error("Unknown equipment action.");
        }
        if (city.Gold < cost) return Error($"You need {cost} gold.");
        next = city with { Gold = city.Gold - cost, Kit = kit };
        return Legal(new CommandQuote { BuildingId = target, GoldDelta = -cost });
    }
}
