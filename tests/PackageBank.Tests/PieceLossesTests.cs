using PackageBank.Core;
using Xunit;

namespace PackageBank.Tests;

/// <summary>
/// The game throws away what a coop, cage or fish pond keeps when it comes down, and a dog loses Mood and Intimacy when
/// its last doghouse goes. Pack up refuses those pieces rather than lose anything.
/// </summary>
public class PieceLossesTests
{
    private static readonly KeptState Nothing = new(Live: 0, HasUpgrades: false, IsCountedDogHouse: false, DogHouses: 0, HasDog: false, IsPenaltyOff: false);

    private static readonly KeptState OnlyDogHouse = Nothing with { IsCountedDogHouse = true, DogHouses = 1, HasDog = true };

    [Fact]
    public void A_piece_that_keeps_nothing_loses_nothing()
    {
        Assert.Null(PieceLosses.Of(Nothing));
    }

    [Fact]
    public void A_coop_with_animals_eggs_or_new_arrivals_in_it_would_lose_them()
    {
        Assert.Equal(PieceLoss.Animals, PieceLosses.Of(Nothing with { Live = 1 }));
    }

    [Fact]
    public void An_empty_coop_with_upgrades_would_lose_the_upgrades()
    {
        Assert.Equal(PieceLoss.Upgrades, PieceLosses.Of(Nothing with { HasUpgrades = true }));
    }

    [Fact]
    public void No_upgrade_built_under_way_or_paid_for_is_no_upgrade()
    {
        Assert.False(PieceLosses.HasUpgrades(tiers: new[] { 0, 0 }, building: 0, handedIn: new[] { 0 }, lamps: 0));
    }

    [Theory]
    [InlineData(1, 0, 0, 0)]
    [InlineData(0, 4200311, 0, 0)]
    [InlineData(0, 0, 2, 0)]
    [InlineData(0, 0, 0, 1)]
    public void A_built_tier_an_upgrade_under_way_materials_handed_in_or_lamps_are_upgrades(int tier, int building, int handedIn, int lamps)
    {
        Assert.True(PieceLosses.HasUpgrades(tiers: new[] { 0, tier }, building, handedIn: new[] { handedIn }, lamps));
    }

    [Fact]
    public void The_last_doghouse_the_game_counts_would_cost_the_dog()
    {
        Assert.Equal(PieceLoss.DogHome, PieceLosses.Of(OnlyDogHouse));
    }

    [Fact]
    public void A_doghouse_with_another_one_still_standing_costs_nothing()
    {
        Assert.Null(PieceLosses.Of(OnlyDogHouse with { DogHouses = 2 }));
    }

    [Fact]
    public void Without_a_dog_or_while_the_game_skips_the_penalty_a_doghouse_costs_nothing()
    {
        Assert.Null(PieceLosses.Of(OnlyDogHouse with { HasDog = false }));
        Assert.Null(PieceLosses.Of(OnlyDogHouse with { IsPenaltyOff = true }));
    }

    [Fact]
    public void A_doghouse_the_game_does_not_count_costs_nothing()
    {
        Assert.Null(PieceLosses.Of(OnlyDogHouse with { IsCountedDogHouse = false }));
    }

    [Fact]
    public void Each_loss_has_a_message_and_a_page_word_in_both_languages()
    {
        foreach (var loss in new[] { PieceLoss.Animals, PieceLoss.Upgrades, PieceLoss.DogHome })
        {
            var message = OutcomeMessage.Describe(new BankOutcome.WouldLose("Coop", loss), isChinese: false);
            var chinese = OutcomeMessage.Describe(new BankOutcome.WouldLose("鸡舍", loss), isChinese: true);

            Assert.Contains("Coop", message);
            Assert.Contains("鸡舍", chinese);
            Assert.NotEqual(Texts.Failed.Pick(false), message);
            Assert.Contains(Texts.Page, word => word.Key == PieceLosses.Key(loss));
        }
    }
}
