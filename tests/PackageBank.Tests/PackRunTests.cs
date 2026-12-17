using PackageBank.Core;
using Xunit;
using static PackageBank.Tests.FakeGame;

namespace PackageBank.Tests;

public class PackRunTests
{
    private static readonly BankLimits Defaults = new(IsLimited: true, Large: 4, Medium: 6, Small: 8, Defense: 4);

    private static Bank BankOf(FakeGame game) => Assert.IsType<BankRead.Ready>(game.Read()).Bank;

    [Fact]
    public void Pack_up_turns_the_placed_piece_into_a_yard_package_in_its_color_that_the_shop_refunds_at_its_own_price()
    {
        var game = new FakeGame();
        var bed = game.OpenMenuOnPiece(Bed, dye: 4);

        var outcome = PackRun.PackMenu(game, Defaults);

        var package = Assert.Single(game.Home);
        Assert.Equal(new BankOutcome.PackedUp("Bed", IsIntoBank: false, IsStory: false), outcome);
        Assert.Equal(bed, Assert.Single(game.TakenDown));
        Assert.Equal((Bed, 4, true, PackRun.PaidUnknown, 0L), (package.ConfigId, package.Dye, package.IsPurchased, package.Paid, package.Source));
        Assert.Equal(2, game.FreeSpots);
    }

    [Fact]
    public void With_no_free_yard_spot_the_piece_goes_straight_into_the_bank_and_comes_out_refundable_in_its_color()
    {
        var game = new FakeGame { FreeSpots = 0 };
        game.OpenMenuOnPiece(Table, dye: 2);

        var outcome = PackRun.PackMenu(game, Defaults);
        game.FreeSpots = 1;
        BankRun.TakeOut(game, BankOf(game).Banked[0].Entry.Slot);

        var back = Assert.Single(game.Home);
        Assert.Equal(new BankOutcome.PackedUp("Table", IsIntoBank: true, IsStory: false), outcome);
        Assert.Equal((Table, 2, true, PackRun.PaidUnknown), (back.ConfigId, back.Dye, back.IsPurchased, back.Paid));
    }

    [Fact]
    public void House_furniture_with_no_shop_price_refunds_its_pawn_price_from_the_yard_and_from_the_bank()
    {
        var game = new FakeGame();
        game.OpenMenuOnPiece(Bed, paid: 25);

        PackRun.PackMenu(game, Defaults);
        game.FreeSpots = 0;
        game.OpenMenuOnPiece(Table, paid: 10);
        PackRun.PackMenu(game, Defaults);
        game.FreeSpots = 1;
        BankRun.TakeOut(game, BankOf(game).Banked[0].Entry.Slot);

        Assert.Equal(new[] { (Bed, 25), (Table, 10) }, game.Home.Select(package => (package.ConfigId, package.Paid)).ToArray());
    }

    [Fact]
    public void A_storage_piece_that_still_holds_items_is_refused_and_stays_where_it_is()
    {
        var game = new FakeGame();
        game.OpenMenuOnPiece(Table, holdsItems: true);

        var outcome = PackRun.PackMenu(game, Defaults);

        Assert.Equal(new BankOutcome.HoldsItems("Table"), outcome);
        Assert.Empty(game.TakenDown);
        Assert.Empty(game.Home);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public void A_piece_that_would_lose_what_it_keeps_is_refused_even_with_room_in_the_bank_and_stays_where_it_is(int freeSpots)
    {
        var game = new FakeGame { FreeSpots = freeSpots };
        game.OpenMenuOnPiece(Bed, loss: PieceLoss.Animals);

        var outcome = PackRun.PackMenu(game, Defaults);

        Assert.Equal(new BankOutcome.WouldLose("Bed", PieceLoss.Animals), outcome);
        Assert.Empty(game.TakenDown);
        Assert.Empty(game.Home);
        Assert.Empty(BankOf(game).Banked);
    }

    [Fact]
    public void A_piece_the_game_will_not_take_down_is_refused_with_the_games_own_reason()
    {
        var game = new FakeGame();
        game.OpenMenuOnPiece(Lamp, block: "Turn it off first");

        var outcome = PackRun.PackMenu(game, Defaults);

        Assert.Equal(new BankOutcome.Blocked("Lamp", "Turn it off first"), outcome);
        Assert.Empty(game.TakenDown);
    }

    [Fact]
    public void With_the_yard_full_and_the_pieces_shelf_full_nothing_is_packed()
    {
        var game = new FakeGame { FreeSpots = 0 };
        game.OpenMenuOnPiece(Bed);

        var outcome = PackRun.PackMenu(game, Defaults with { Large = 0 });

        Assert.Equal(new BankOutcome.NoRoom("Bed"), outcome);
        Assert.Empty(game.TakenDown);
        Assert.Empty(game.Counters);
    }

    [Fact]
    public void With_the_yard_full_a_piece_the_bank_has_no_shelf_for_is_refused()
    {
        var game = new FakeGame { FreeSpots = 0 };
        game.OpenMenuOnPiece(Barricade);

        Assert.Equal(new BankOutcome.NoRoom("Barricade"), PackRun.PackMenu(game, Defaults));
        Assert.Empty(game.TakenDown);
    }

    [Fact]
    public void A_piece_with_no_bank_shelf_still_packs_up_into_a_free_yard_spot()
    {
        var game = new FakeGame();
        game.OpenMenuOnPiece(Barricade);

        Assert.IsType<BankOutcome.PackedUp>(PackRun.PackMenu(game, Defaults));
        Assert.Equal(Barricade, Assert.Single(game.Home).ConfigId);
    }

    [Fact]
    public void A_story_piece_packs_up_and_says_so()
    {
        var game = new FakeGame();
        game.OpenMenuOnPiece(Recorder, isStory: true);

        var outcome = PackRun.PackMenu(game, Defaults);

        Assert.Equal(new BankOutcome.PackedUp("Recorder", IsIntoBank: false, IsStory: true), outcome);
        Assert.Contains("story", OutcomeMessage.Describe(outcome, isChinese: false));
    }

    [Fact]
    public void Packing_up_on_the_Layout_screen_tells_the_player_to_leave_Layout_to_install_the_package()
    {
        var game = new FakeGame();
        game.OpenMenuOnPiece(Bed, isInLayout: true);

        var outcome = PackRun.PackMenu(game, Defaults);

        Assert.Equal(new BankOutcome.PackedUp("Bed", IsIntoBank: false, IsStory: false, IsInLayout: true), outcome);
        Assert.EndsWith("Leave Layout to install it.", OutcomeMessage.Describe(outcome, isChinese: false));
    }

    [Fact]
    public void A_piece_packed_into_the_bank_on_the_Layout_screen_gets_no_Layout_hint()
    {
        var game = new FakeGame { FreeSpots = 0 };
        game.OpenMenuOnPiece(Bed, isInLayout: true);

        var message = OutcomeMessage.Describe(PackRun.PackMenu(game, Defaults), isChinese: false);

        Assert.DoesNotContain("Layout", message);
    }

    [Fact]
    public void Pack_up_with_the_click_menu_already_shut_packs_nothing()
    {
        var game = new FakeGame();

        Assert.Equal(new BankOutcome.Gone(), PackRun.PackMenu(game, Defaults));
    }

    [Fact]
    public void With_PackUp_off_a_press_left_over_from_before_packs_nothing()
    {
        var game = new FakeGame();
        game.OpenMenuOnPiece(Bed);

        var outcome = PackRun.PackMenu(game, Defaults with { IsPackUpOn = false });

        Assert.Equal(new BankOutcome.Gone(), outcome);
        Assert.Empty(game.TakenDown);
        Assert.Empty(game.Home);
    }

    [Fact]
    public void A_piece_the_game_failed_to_take_down_is_reported_as_a_failure()
    {
        var game = new FakeGame { IsPackUpBroken = true };
        game.OpenMenuOnPiece(Bed);

        Assert.Equal(new BankOutcome.Failed(), PackRun.PackMenu(game, Defaults));
        Assert.Empty(game.Home);
    }

    // Taking a coop down throws its manure away (the game's demolish keeps only upgrade items), while the coop's Clean
    // button moves it into the player's inventory. Pack up does the same before the coop comes down.
    [Fact]
    public void Packing_up_a_coop_moves_its_manure_into_the_players_inventory()
    {
        var game = new FakeGame();
        game.OpenMenuOnPiece(Coop, manure: 6);

        var outcome = PackRun.PackMenu(game, Defaults);

        Assert.Equal(new BankOutcome.PackedUp("Coop", IsIntoBank: false, IsStory: false), outcome);
        Assert.Equal(6, game.ManureInInventory);
        Assert.Single(game.TakenDown);
    }

    [Fact]
    public void With_no_room_in_the_inventory_for_all_the_manure_the_coop_stays_put_and_nothing_is_lost()
    {
        var game = new FakeGame { ManureRoom = 2 };
        game.OpenMenuOnPiece(Coop, manure: 6);

        var outcome = PackRun.PackMenu(game, Defaults);

        Assert.Equal(new BankOutcome.ManureLeft("Coop"), outcome);
        Assert.Equal(2, game.ManureInInventory);
        Assert.Equal(4, game.Piece?.Manure);
        Assert.Empty(game.TakenDown);
        Assert.Empty(game.Home);
        Assert.Empty(BankOf(game).Banked);
    }

    [Fact]
    public void A_coop_that_is_refused_for_something_else_keeps_its_manure()
    {
        var game = new FakeGame();
        game.OpenMenuOnPiece(Coop, manure: 6, loss: PieceLoss.Animals);

        PackRun.PackMenu(game, Defaults);

        Assert.Equal(0, game.ManureInInventory);
        Assert.Empty(game.TakenDown);
    }

    [Fact]
    public void A_piece_with_a_look_keeps_it_through_the_yard_the_bank_and_back()
    {
        var game = new FakeGame();
        game.OpenMenuOnPiece(Bed, skin: Christmas);

        PackRun.PackMenu(game, Defaults);
        BankRun.Store(game, Defaults, Assert.Single(game.Home).Id);
        var banked = Assert.Single(BankOf(game).Banked).Entry;
        BankRun.TakeOut(game, banked.Slot);

        Assert.Equal(Christmas, banked.Skin);
        Assert.Equal(Christmas, Assert.Single(game.Home).Skin);
    }

    [Fact]
    public void With_no_free_yard_spot_a_piece_with_a_look_goes_into_the_bank_with_it()
    {
        var game = new FakeGame { FreeSpots = 0 };
        game.OpenMenuOnPiece(Table, skin: Christmas);

        PackRun.PackMenu(game, Defaults);

        Assert.Equal(Christmas, Assert.Single(BankOf(game).Banked).Entry.Skin);
    }
}
