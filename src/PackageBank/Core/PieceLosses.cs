using System.Collections.Generic;
using System.Linq;

namespace PackageBank.Core;

/// <summary>
/// What a placed piece keeps that taking it down would throw away. Live is the animals, eggs and new arrivals in a coop,
/// cage or fish pond. HasUpgrades is an upgrade built onto it or under way, materials handed in for one, or heat lamps.
/// IsCountedDogHouse is a doghouse the game counts as the dog's home, and DogHouses is how many it counts. HasDog is a
/// dog as the pet. IsPenaltyOff is when the game skips the doghouse penalty: pet changes locked, or before the disaster.
/// </summary>
public sealed record KeptState(int Live, bool HasUpgrades, bool IsCountedDogHouse, int DogHouses, bool HasDog, bool IsPenaltyOff);

public enum PieceLoss
{
    Animals,
    Upgrades,
    DogHome,
}

/// <summary>
/// Pack up never throws anything away. Taking a piece down drops its ammo and fuel next to it and gives its mods back,
/// but the animals in a coop, cage or fish pond and the upgrades built onto it are gone (HusbandryComponent.OnDestroy
/// keeps nothing), and taking away the dog's last doghouse costs the dog Mood and Intimacy
/// (PetManager.OnDogHouseRemoved). Pack up refuses those pieces instead. The manure is gone too, but that one can be
/// kept: Pack up moves it into the player's inventory first (PackRun).
/// </summary>
public static class PieceLosses
{
    public static PieceLoss? Of(KeptState state)
    {
        if (state.Live > 0) return PieceLoss.Animals;
        if (state.HasUpgrades) return PieceLoss.Upgrades;
        if (state.IsCountedDogHouse && state.HasDog && !state.IsPenaltyOff && state.DogHouses <= 1) return PieceLoss.DogHome;

        return null;
    }

    /// <summary>
    /// A tier built, an upgrade under way (its id, 0 for none), materials handed in for one, or heat lamps, which the
    /// game counts apart from the tiers.
    /// </summary>
    public static bool HasUpgrades(IEnumerable<int> tiers, int building, IEnumerable<int> handedIn, int lamps) =>
        building != 0 || lamps > 0 || tiers.Any(tier => tier > 0) || handedIn.Any(count => count > 0);

    /// <summary>The key page.js looks the menu tip up by.</summary>
    public static string Key(PieceLoss loss) => loss switch
    {
        PieceLoss.Animals => "losesAnimals",
        PieceLoss.Upgrades => "losesUpgrades",
        _ => "losesDogHome",
    };
}
