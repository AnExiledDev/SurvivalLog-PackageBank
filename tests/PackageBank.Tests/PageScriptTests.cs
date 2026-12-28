using PackageBank.Core;
using Xunit;
using static PackageBank.Tests.FakeGame;

namespace PackageBank.Tests;

/// <summary>page.js fed the real core's view the way the plugin feeds it: the panel, the HUD button and the shop's bank.</summary>
public class PageScriptTests
{
    private static readonly BankLimits Defaults = new(IsLimited: true, Large: 4, Medium: 6, Small: 8, Defense: 4);

    private static string ViewOf(FakeGame game, BankLimits? limits = null) => BankView.Of(game.Read(), limits ?? Defaults) ?? throw new InvalidOperationException("no view");

    /// <summary>A yard with a bed and a lamp bought from the shop, and a table already in the bank.</summary>
    private static FakeGame Yard(out HomePackage bed, out HomePackage lamp)
    {
        var game = new FakeGame();
        BankRun.Store(game, Defaults, game.Add(Table).Id);
        bed = game.Add(Bed, paid: 450);
        lamp = game.Add(Lamp, paid: 40);
        game.Shop = new List<ShopRow> { new(0, Bed, 450), new(1, Lamp, 40) };

        return game;
    }

    /// <summary>The shop open on the yard's two rows, with the bank's view sent and one page check run.</summary>
    private static PageScript InShop(FakeGame game, BankLimits? limits = null)
    {
        var page = new PageScript();

        page.Run("openShop(['Bed', 'Lamp'])");
        page.Shop(ViewOf(game, limits));
        page.Poll();

        return page;
    }

    // ===== The panel =====

    private const string Panel = "shownText(document.getElementById('pb-root'))";
    private const string YardList = "column(0)";
    private const string BankList = "column(1)";

    [Fact]
    public void The_panel_lists_the_yard_and_the_bank_and_a_bank_press_names_the_package()
    {
        var game = Yard(out var bed, out _);
        var page = new PageScript();

        page.Open(ViewOf(game));
        page.Click($"panelButton('store', '{bed.Id}')");

        Assert.Equal(new PageCommand.Store(bed.Id), Assert.Single(page.Sent));
        Assert.True(page.Is("panelButton('takeout', 0)"));
        Assert.Contains("Table", page.Text($"shownText({BankList})"));
        Assert.Contains("2 in the yard, 1 in the bank", page.Text(Panel));
    }

    [Fact]
    public void Each_shelf_shows_what_is_banked_on_it_against_its_limit_and_what_waits_in_the_yard()
    {
        var page = new PageScript();

        page.Open(ViewOf(Yard(out _, out _)));

        Assert.Equal("Medium1 / 60 in the yard", page.Text("shownText(panelButton('shelf', 'medium'))"));
        Assert.Equal("scaleX(0.17)", page.Text("panelButton('shelf', 'medium').querySelector('.ex-bar').firstChild.style.transform"));
        Assert.Equal("Large0 / 41 in the yard", page.Text("shownText(panelButton('shelf', 'large'))"));
        Assert.Equal("Story Items00 in the yardNo limit", page.Text("shownText(panelButton('shelf', 'story'))"));
        Assert.Equal("All12 in the yard", page.Text("shownText(panelButton('shelf', ''))"));
    }

    [Fact]
    public void With_limits_off_no_shelf_has_a_limit()
    {
        var page = new PageScript();

        page.Open(ViewOf(Yard(out _, out _), Defaults with { IsLimited = false }));

        Assert.Equal("Medium10 in the yardNo limit", page.Text("shownText(panelButton('shelf', 'medium'))"));
        Assert.Equal(0, page.Count("document.querySelectorAll('.ex-bar').filter(isShown)"));
    }

    [Fact]
    public void Both_lists_are_grouped_by_shelf_in_the_order_of_the_shelves()
    {
        var game = Yard(out _, out _);
        game.Add(Sandbags);
        game.Add(Bed);
        var page = new PageScript();

        page.Open(ViewOf(game));

        Assert.Equal("Large2|Small1|Defenses1", page.Text("shelfNames(0)"));
        Assert.Equal("Medium1", page.Text("shelfNames(1)"));
        Assert.Equal("Bed|Bed|Lamp|Sandbags", page.Text("shownRows(0).map(function (row) { return row.querySelector('b').textContent; }).join('|')"));
    }

    [Fact]
    public void A_full_shelf_greys_its_yard_packages_says_so_once_on_the_group_and_sends_nothing()
    {
        var game = Yard(out var bed, out _);
        game.Add(Bed);
        var page = new PageScript();

        page.Open(ViewOf(game, Defaults with { Large = 0 }));
        page.Click($"panelButton('store', '{bed.Id}')");

        Assert.Empty(page.Sent);
        Assert.True(page.Is($"panelButton('store', '{bed.Id}').disabled"));
        Assert.Equal("Large2bank full|Small1", page.Text("shelfNames(0)"));
        Assert.DoesNotContain("Bank full", page.Text("shownText(rowNamed(0, 'Bed'))"));
        Assert.True(page.Is("panelButton('shelf', 'large').classList.contains('full')"));
    }

    [Fact]
    public void A_package_refused_for_a_reason_of_its_own_says_why_under_its_name()
    {
        var game = Yard(out _, out _);
        var busy = game.Add(Lamp, isBusy: true);
        var page = new PageScript();

        page.Open(ViewOf(game));
        page.Click($"panelButton('store', '{busy.Id}')");

        Assert.Empty(page.Sent);
        Assert.Equal(1, page.Count("shownRows(0).filter(function (row) { return shownText(row).indexOf('Being moved or installed') >= 0; })"));
    }

    [Fact]
    public void With_no_free_spot_the_bank_list_says_so_once_and_every_take_out_is_greyed()
    {
        var game = Yard(out _, out _);
        BankRun.Store(game, Defaults, game.Add(Table, dye: 3).Id);
        game.FreeSpots = 0;
        var page = new PageScript();

        page.Open(ViewOf(game));
        page.Click("panelButton('takeout', 0)");
        page.Click("panelButton('takeout', 1)");

        Assert.Empty(page.Sent);
        Assert.Contains("Install, refund or bank a package to make room, then take one out.", page.Text($"shownText({BankList})"));
        Assert.True(page.Is("panelButton('takeout', 1).disabled"));
        Assert.Contains("0 free package spots in the yard", page.Text(Panel));
        Assert.True(page.Is("document.querySelector('.pb-spots').classList.contains('ex-bad')"));
    }

    [Fact]
    public void One_free_spot_is_counted_in_the_singular()
    {
        var game = Yard(out _, out _);
        game.FreeSpots = 1;
        var page = new PageScript();

        page.Open(ViewOf(game));

        Assert.Equal("1 free package spot in the yard", page.Text("document.querySelector('.pb-spots').textContent"));
    }

    [Fact]
    public void The_free_spots_line_picks_its_form_from_the_words_the_plugin_sends()
    {
        var game = Yard(out _, out _);
        var page = new PageScript();
        page.Run(Texts.Words.Script(isChinese: false));

        game.FreeSpots = 1;
        page.Open(ViewOf(game));
        Assert.Equal("1 free package spot in the yard", page.Text("document.querySelector('.pb-spots').textContent"));

        game.FreeSpots = 3;
        page.Open(ViewOf(game));
        Assert.Equal("3 free package spots in the yard", page.Text("document.querySelector('.pb-spots').textContent"));

        page.Run(Texts.Words.Script(isChinese: true));
        page.Open(ViewOf(game));
        Assert.Equal("屋外空地上有 3 个空的包裹位置", page.Text("document.querySelector('.pb-spots').textContent"));
    }

    [Fact]
    public void A_shelf_press_shows_only_that_shelf_in_both_lists_and_a_second_press_shows_all_again()
    {
        var page = new PageScript();
        page.Open(ViewOf(Yard(out _, out _)));

        page.Click("panelButton('shelf', 'large')");

        Assert.Empty(page.Sent);
        Assert.Contains("Bed", page.Text($"shownText({YardList})"));
        Assert.DoesNotContain("Lamp", page.Text($"shownText({YardList})"));
        Assert.Contains("Nothing from the Large shelf here.", page.Text($"shownText({BankList})"));
        Assert.True(page.Is("panelButton('shelf', 'large').classList.contains('on')"));

        page.Click("panelButton('shelf', 'large')");

        Assert.Contains("Lamp", page.Text($"shownText({YardList})"));
        Assert.Contains("Table", page.Text($"shownText({BankList})"));
        Assert.True(page.Is("panelButton('shelf', '').classList.contains('on')"));
    }

    [Fact]
    public void The_All_shelf_shows_everything_again_and_a_new_bank_view_keeps_the_picked_shelf()
    {
        var game = Yard(out var bed, out _);
        var page = new PageScript();
        page.Open(ViewOf(game));
        page.Click("panelButton('shelf', 'small')");

        page.Run($"window.__slpkgbank.setData({ViewOf(game)})");

        Assert.DoesNotContain("Bed", page.Text($"shownText({YardList})"));

        page.Click("panelButton('shelf', '')");

        Assert.Contains("Bed", page.Text($"shownText({YardList})"));
        Assert.Empty(page.Sent);
    }

    [Fact]
    public void Packages_that_are_the_same_share_a_row_and_its_button_moves_one_of_them()
    {
        var game = new FakeGame();
        var first = game.Add(Lamp, paid: 40);
        game.Add(Lamp, paid: 40);
        var red = game.Add(Lamp, paid: 40, dye: 3);
        var page = new PageScript();

        page.Open(ViewOf(game));

        Assert.Equal(2, page.Count("shownRows(0)"));
        Assert.Equal("Small3", page.Text("shelfNames(0)"));
        Assert.Contains("x2", page.Text("shownText(shownRows(0)[0])"));
        Assert.Contains("Red", page.Text("shownText(shownRows(0)[1])"));

        page.Click($"panelButton('store', '{red.Id}')");
        page.Status("Lamp put in the bank.");
        page.Click($"panelButton('store', '{first.Id}')");

        Assert.Equal(new PageCommand[] { new PageCommand.Store(red.Id), new PageCommand.Store(first.Id) }, page.Sent);
    }

    [Fact]
    public void The_search_leaves_only_packages_with_that_name_in_both_lists()
    {
        var page = new PageScript();
        page.Open(ViewOf(Yard(out _, out _)));

        page.Search("  LAM ");

        Assert.Equal("Small1", page.Text("shelfNames(0)"));
        Assert.Contains("Nothing matches.", page.Text($"shownText({BankList})"));

        page.Click("panelButton('clear')");

        Assert.Equal("Large1|Small1", page.Text("shelfNames(0)"));
        Assert.Equal("", page.Text("document.querySelector('.pb-left').querySelector('input').value"));
        Assert.False(page.Is("panelButton('clear')"));
    }

    [Fact]
    public void Bank_all_takes_what_the_shelf_and_the_search_show_and_leaves_out_what_cannot_go()
    {
        var game = Yard(out var bed, out var lamp);
        game.Add(Lamp, isBusy: true);
        game.Add(Barricade);
        var page = new PageScript();
        page.Open(ViewOf(game));

        page.Click("panelButton('all', 'home')");
        page.Status("2 packages put in the bank.");
        page.Search("lamp");
        page.Click("panelButton('all', 'home')");

        var banked = page.Sent.OfType<PageCommand.StoreAll>().ToArray();

        Assert.Equal(new[] { bed.Id, lamp.Id }, banked[0].PackageIds);
        Assert.Equal(new[] { lamp.Id }, banked[1].PackageIds);
    }

    [Fact]
    public void Take_out_all_names_every_banked_package_and_is_greyed_with_no_free_spot()
    {
        var game = Yard(out var bed, out _);
        BankRun.Store(game, Defaults, bed.Id);
        var page = new PageScript();
        page.Open(ViewOf(game));

        page.Click("panelButton('all', 'bank')");
        page.Status("2 packages taken out of the bank.");

        Assert.Equal(new long[] { 0, 1 }, Assert.IsType<PageCommand.TakeOutAll>(Assert.Single(page.Sent)).Slots.OrderBy(slot => slot));

        game.FreeSpots = 0;
        page.Show(ViewOf(game));
        page.Click("panelButton('all', 'bank')");

        Assert.Single(page.Sent);
        Assert.True(page.Is("panelButton('all', 'bank').disabled"));
    }

    [Fact]
    public void A_picked_package_shows_what_it_is_and_stays_picked_when_it_goes_into_the_bank()
    {
        var game = Yard(out _, out _);
        var red = game.Add(Lamp, paid: 1200, dye: 3, skin: Christmas);
        game.Facts[Lamp] = new PackageFacts("Lights up a room.", "Tabletop", 1.5f, 12);
        var page = new PageScript();
        page.Open(ViewOf(game));

        page.Click("shownRows(0)[2]");

        const string Rest = "Refund: $1,200|Build spot: Tabletop|Power: 1.5 per 10 min|Storage: 12 slots|Color: Red|Look: Christmas";
        Assert.Equal("In the yard: 2|In the bank: 0|" + Rest, page.Text("facts()"));
        Assert.Contains("Lights up a room.", page.Text("shownText(document.querySelector('.pb-det'))"));
        Assert.Empty(page.Sent);

        BankRun.Store(game, Defaults, red.Id);
        page.Show(ViewOf(game));

        Assert.Equal("In the yard: 1|In the bank: 1|" + Rest, page.Text("facts()"));
        Assert.True(page.Is("shownRows(1)[1].classList.contains('on')"));
    }

    [Fact]
    public void The_details_of_a_stack_can_move_all_of_it()
    {
        var game = new FakeGame();
        var ids = Enumerable.Range(0, 3).Select(_ => game.Add(Lamp, paid: 40).Id).ToList();
        game.Add(Bed);
        var page = new PageScript();
        page.Open(ViewOf(game));

        Assert.False(page.Is("panelButton('group')"));

        page.Click("rowNamed(0, 'Lamp')");
        page.Click("panelButton('group')");

        Assert.Equal(ids, Assert.IsType<PageCommand.StoreAll>(Assert.Single(page.Sent)).PackageIds);
    }

    [Fact]
    public void A_long_list_draws_its_first_rows_only_and_Bank_all_still_takes_the_rest()
    {
        var game = new FakeGame();
        for (var i = 0; i < 100; i++) game.Add(Lamp, paid: i);
        var page = new PageScript();

        page.Open(ViewOf(game, Defaults with { IsLimited = false }));
        page.Click("panelButton('all', 'home')");

        Assert.Equal(40, page.Count("shownRows(0)"));
        Assert.Equal("Small100", page.Text("shelfNames(0)"));
        Assert.Equal(100, Assert.IsType<PageCommand.StoreAll>(Assert.Single(page.Sent)).PackageIds.Count);
    }

    [Fact]
    public void Empty_lists_say_what_to_do_next()
    {
        var page = new PageScript();

        page.Open(ViewOf(new FakeGame()));

        Assert.Contains("Packages you buy in the build shop land here.", page.Text($"shownText({YardList})"));
        Assert.Contains("Press Bank on a package in the yard to store it here.", page.Text($"shownText({BankList})"));
        Assert.DoesNotContain("No free package spot", page.Text($"shownText({BankList})"));
    }

    [Fact]
    public void A_second_press_waits_for_the_answer_to_the_first()
    {
        var game = Yard(out var bed, out var lamp);
        var page = new PageScript();
        page.Open(ViewOf(game));

        page.Click($"panelButton('store', '{bed.Id}')");
        page.Click($"panelButton('store', '{lamp.Id}')");
        page.Status("Bed put in the bank.");
        page.Click($"panelButton('store', '{lamp.Id}')");

        Assert.Equal(new PageCommand[] { new PageCommand.Store(bed.Id), new PageCommand.Store(lamp.Id) }, page.Sent);
    }

    [Fact]
    public void The_panel_takes_the_words_the_plugin_sends_for_a_chinese_game()
    {
        var page = new PageScript();

        page.Run(Texts.Words.Script(isChinese: true));
        page.Open(ViewOf(new FakeGame()));

        Assert.Contains("屋外空地上没有包裹。", page.Text(Panel));
        Assert.Contains("屋外空地上 0 个，仓库中 0 个", page.Text(Panel));
        Assert.Contains("无上限", page.Text(Panel));
    }

    // ===== The HUD button =====

    [Fact]
    public void At_home_the_HUD_gets_a_button_that_opens_the_panel_and_it_goes_when_the_player_leaves()
    {
        var page = new PageScript();
        page.Run("openHud()");

        page.Live(true);
        page.Click("hudButton()");

        Assert.Equal(new PageCommand.Toggle(), Assert.Single(page.Sent));

        page.Live(false);

        Assert.False(page.Is("hudButton()"));
    }

    [Fact]
    public void The_HUD_button_carries_its_place_for_the_toolkits_four_high_layout_in_both_HUDs()
    {
        var page = new PageScript();
        page.Run("openHud(); openPrepHud()");

        page.Live(true);

        Assert.Equal("20", page.Text("hudButton().getAttribute('data-etk-dock')"));
        Assert.Equal("20", page.Text("prepHudButton().getAttribute('data-etk-dock')"));
    }

    [Fact]
    public void In_the_countdown_before_the_disaster_the_HUD_gets_the_same_button_in_that_HUDs_own_markup()
    {
        var page = new PageScript();
        page.Run("openPrepHud()");

        page.Live(true);
        page.Click("prepHudButton().querySelector('button')");

        Assert.Equal(new PageCommand.Toggle(), Assert.Single(page.Sent));
        Assert.True(page.Is("prepHudButton().classList.contains('tooltip-wrapper')"));
        Assert.Equal("Package Bank", page.Text("prepHudButton().querySelector('.tip-name').textContent"));
    }

    // ===== The build shop =====

    [Fact]
    public void Each_shop_row_gets_a_bank_button_after_its_refund_button_that_banks_that_row()
    {
        var page = InShop(Yard(out _, out _));

        page.Click("shopBankButton(1)");

        Assert.Equal("Bank", page.Text("shopRows()[1].children[2].textContent"));
        Assert.Equal("Refund", page.Text("shopRows()[1].children[1].textContent"));
        Assert.Equal(new PageCommand.StoreShopRow(1), Assert.Single(page.Sent));
    }

    [Fact]
    public void A_shop_row_the_bank_would_refuse_is_greyed_and_sends_nothing()
    {
        var page = InShop(Yard(out _, out _), Defaults with { Large = 0 });

        page.Click("shopBankButton(0)");

        Assert.True(page.Is("shopBankButton(0).disabled"));
        Assert.Empty(page.Sent);
    }

    [Fact]
    public void A_shop_row_with_no_bought_yard_package_behind_it_gets_no_bank_button()
    {
        var game = Yard(out _, out _);
        game.Shop!.Add(new ShopRow(2, Recorder, 0));
        var page = new PageScript();
        page.Run("openShop(['Bed', 'Lamp', 'Recorder'])");

        page.Shop(ViewOf(game));
        page.Poll();

        Assert.True(page.Is("shopBankButton(1)"));
        Assert.False(page.Is("shopBankButton(2)"));
    }

    [Fact]
    public void Banked_packages_are_listed_under_the_shops_rows_and_can_be_taken_out_there()
    {
        var page = InShop(Yard(out _, out _));

        page.Click("shopTakeOut(0)");

        Assert.Contains("Table", page.Text("shopBank().textContent"));
        Assert.True(page.Is("shopPage().querySelector('.left-content-wrapper').children[2] === shopBank()"));
        Assert.Equal(new PageCommand.TakeOut(0), Assert.Single(page.Sent));
    }

    [Fact]
    public void With_no_free_spot_the_shops_take_out_is_greyed_with_the_reason()
    {
        var game = Yard(out _, out _);
        game.FreeSpots = 0;
        var page = InShop(game);

        page.Click("shopTakeOut(0)");

        Assert.Empty(page.Sent);
        Assert.Contains("No free package spot", page.Text("shopBank().textContent"));
    }

    [Fact]
    public void A_row_the_shop_adds_after_a_buy_gets_its_button_and_the_bank_stays_under_the_rows()
    {
        var game = Yard(out _, out _);
        var page = InShop(game);
        game.Add(Lamp, paid: 40);
        game.Shop!.Add(new ShopRow(2, Lamp, 40));

        page.Run("addShopRow('Lamp')");
        page.Shop(ViewOf(game));
        page.Poll();

        Assert.True(page.Is("shopBankButton(2)"));
        Assert.True(page.Is("shopPage().querySelector('.left-content-wrapper').children[3] === shopBank()"));
    }

    [Fact]
    public void When_the_shop_closes_everything_the_bank_added_comes_back_out()
    {
        var page = InShop(Yard(out _, out _));

        page.Shop(null);

        Assert.False(page.Is("shopBank()"));
        Assert.Equal(0, page.Count("shopPage().querySelectorAll('.pb-bank-btn')"));
    }

    [Fact]
    public void A_banked_packages_icon_in_the_shop_is_read_from_the_web_folder_not_the_shops_own_folder()
    {
        var game = Yard(out _, out _);
        game.Icons[Table] = "Res/Furniture/table.png";
        var page = InShop(game);

        Assert.Equal("https://game.local/WebUI/Res/Furniture/table.png", page.Text("shopBank().querySelector('img').src"));
    }

    // ===== The click menu =====

    /// <summary>The game's click menu open on a yard package, with the bank's view sent and one page check run.</summary>
    private static PageScript InMenu(FakeGame game, HomePackage package, BankLimits? limits = null)
    {
        var page = new PageScript();
        game.Menu = package.Id;

        page.Run("openMenu(['Install', 'Return'])");
        page.Shop(ViewOf(game, limits));
        page.Poll();

        return page;
    }

    [Fact]
    public void The_click_menu_on_a_yard_package_gets_a_bank_entry_that_banks_what_the_menu_is_open_on()
    {
        var game = Yard(out var bed, out _);
        var page = InMenu(game, bed);

        page.Click("menuBank()");

        Assert.Equal(3, page.Count("menuEntries()"));
        Assert.Equal("Bank", page.Text("menuBank().querySelector('.menu-btn-text').textContent"));
        Assert.Equal(new PageCommand.StoreMenu(), Assert.Single(page.Sent));
    }

    [Fact]
    public void A_click_menu_bank_entry_the_bank_would_refuse_is_locked_with_its_reason_and_sends_nothing()
    {
        var game = Yard(out var bed, out _);
        var page = InMenu(game, bed, Defaults with { Large = 0 });

        page.Click("menuBank()");

        Assert.True(page.Is("menuBank().classList.contains('locked')"));
        Assert.Contains("Bank full for this size", page.Text("menuBank().textContent"));
        Assert.Empty(page.Sent);
    }

    [Fact]
    public void The_click_menu_bank_entry_goes_when_the_menu_is_no_longer_on_a_package()
    {
        var game = Yard(out var bed, out _);
        var page = InMenu(game, bed);
        game.Menu = null;

        page.Shop(ViewOf(game));

        Assert.False(page.Is("menuBank()"));
        Assert.Equal(2, page.Count("menuEntries()"));
    }

    [Fact]
    public void A_click_menu_drawn_after_the_view_arrived_gets_its_bank_entry_last_without_waiting_for_the_page_check()
    {
        var game = Yard(out var bed, out _);
        var page = new PageScript();
        page.Run("openMenu(['Install', 'Return'])");
        page.Poll();
        page.Run("pageOf(/SelectMenu/).getElementById('menu-container').textContent = ''");
        game.Menu = bed.Id;
        page.Shop(ViewOf(game));

        Assert.False(page.Is("menuBank()"));

        page.Run("openMenu(['Install', 'Return']); settle()");

        Assert.True(page.Is("menuBank()"));
        Assert.Equal("Bank", page.Text("menuEntries()[2].querySelector('.menu-btn-text').textContent"));
    }

    [Fact]
    public void A_click_menu_page_made_after_the_view_arrived_gets_its_bank_entry_as_the_game_draws_it_without_waiting_for_the_page_check()
    {
        var game = Yard(out var bed, out _);
        var page = new PageScript();
        game.Menu = bed.Id;
        page.Shop(ViewOf(game));
        page.Run("frame('https://game.local/UI/SelectMenu/SelectMenu.html'); settle()");

        page.Run("openMenu(['Install', 'Return']); settle()");

        Assert.True(page.Is("menuBank()"));
        Assert.Equal("Bank", page.Text("menuEntries()[2].querySelector('.menu-btn-text').textContent"));
    }

    /// <summary>The game's click menu open on a placed piece, with the bank's view sent and one page check run.</summary>
    private static PageScript InPieceMenu(FakeGame game)
    {
        var page = new PageScript();

        page.Run("openMenu(['Move', 'Dismantle'])");
        page.Shop(ViewOf(game));
        page.Poll();

        return page;
    }

    [Fact]
    public void The_click_menu_on_a_placed_piece_gets_a_pack_up_entry_that_packs_what_the_menu_is_open_on()
    {
        var game = new FakeGame();
        game.OpenMenuOnPiece(Table);
        var page = InPieceMenu(game);

        page.Click("menuPack()");

        Assert.False(page.Is("menuBank()"));
        Assert.Equal("Pack up", page.Text("menuEntries()[2].querySelector('.menu-btn-text').textContent"));
        Assert.Equal(new PageCommand.PackMenu(), Assert.Single(page.Sent));
    }

    [Fact]
    public void A_pack_up_entry_on_a_blocked_piece_is_locked_with_the_games_reason_and_sends_nothing()
    {
        var game = new FakeGame();
        game.OpenMenuOnPiece(Lamp, block: "Turn it off first");
        var page = InPieceMenu(game);

        page.Click("menuPack()");

        Assert.True(page.Is("menuPack().classList.contains('locked')"));
        Assert.Contains("Turn it off first", page.Text("menuPack().textContent"));
        Assert.Empty(page.Sent);
    }

    [Fact]
    public void A_pack_up_entry_on_a_coop_with_animals_is_locked_with_what_would_be_lost_and_sends_nothing()
    {
        var game = new FakeGame();
        game.OpenMenuOnPiece(Bed, loss: PieceLoss.Animals);
        var page = InPieceMenu(game);

        page.Click("menuPack()");

        Assert.True(page.Is("menuPack().classList.contains('locked')"));
        Assert.Contains("Take the animals and eggs out first", page.Text("menuPack().textContent"));
        Assert.Empty(page.Sent);
    }

    [Fact]
    public void A_pack_up_entry_on_a_story_piece_stays_usable_and_warns()
    {
        var game = new FakeGame();
        game.OpenMenuOnPiece(Recorder, isStory: true);
        var page = InPieceMenu(game);

        page.Click("menuPack()");

        Assert.False(page.Is("menuPack().classList.contains('locked')"));
        Assert.Contains("The story uses this", page.Text("menuPack().textContent"));
        Assert.Equal(new PageCommand.PackMenu(), Assert.Single(page.Sent));
    }

    // The game's reason may end its sentence (in English) or not (in Chinese), so the story warning is a separate part
    // of the tooltip, split off by the game's divider, and never glued on after it.
    [Fact]
    public void A_blocked_story_piece_shows_the_reason_and_the_story_warning_as_two_parts_of_its_tooltip()
    {
        var game = new FakeGame();
        game.OpenMenuOnPiece(Lamp, block: "Turn it off first", isStory: true);
        var page = InPieceMenu(game);

        var parts = page.Text("menuPack().querySelector('.menu-btn-tooltip').children.map(function (n) { return n.className + ':' + n.textContent; }).join('|')");

        Assert.Equal("tip-text:Turn it off first|tip-divider:|tip-text:" + Texts.Page.Single(w => w.Key == "storyWarn").Phrase.En, parts);
    }

    [Fact]
    public void The_pack_up_entry_goes_once_the_piece_is_packed()
    {
        var game = new FakeGame();
        game.OpenMenuOnPiece(Table);
        var page = InPieceMenu(game);

        PackRun.PackMenu(game, Defaults);
        page.Shop(ViewOf(game));

        Assert.False(page.Is("menuPack()"));
        Assert.Equal(2, page.Count("menuEntries()"));
    }

    // ===== What a check costs =====

    /// <summary>Every page the bank adds to open, the HUD button and the shop's bank placed, and the click menu shut.</summary>
    private static PageScript AllPlaced(FakeGame game)
    {
        var page = new PageScript();

        page.Run("openHud(); openPrepHud(); openShop(['Bed', 'Lamp']); openMenu(['Install', 'Return']); settle()");
        page.Live(true);
        page.Shop(ViewOf(game));
        page.Poll();
        page.Run("settle()");

        return page;
    }

    [Fact]
    public void Once_everything_is_placed_a_page_check_searches_no_page()
    {
        var page = AllPlaced(Yard(out _, out _));

        page.Run("searches = 0; poll(); poll(); settle()");

        Assert.Equal(0, page.Number("searches"));
        Assert.True(page.Is("hudButton() && prepHudButton() && shopBankButton(0) && shopBankButton(1) && shopBank()"));
    }

    /// <summary>The first check that sees a page may look once for a button an older copy of the script left there.</summary>
    [Fact]
    public void With_no_game_loaded_and_the_shop_shut_a_page_check_searches_no_page_and_adds_nothing()
    {
        var page = new PageScript();
        page.Run("openHud(); openShop(['Bed']); openMenu(['Install', 'Return']); settle(); poll()");
        page.Live(false);
        page.Shop(null);

        page.Run("searches = 0; poll(); poll(); settle()");

        Assert.Equal(0, page.Number("searches"));
        Assert.False(page.Is("hudButton()"));
        Assert.False(page.Is("shopBank()"));
        Assert.False(page.Is("menuBank()"));
    }

    [Fact]
    public void A_shop_row_that_loses_its_bank_button_gets_it_back_at_the_next_check()
    {
        var page = AllPlaced(Yard(out _, out _));

        page.Run("shopBankButton(1).remove()");
        page.Poll();

        Assert.True(page.Is("shopBankButton(1)"));
        Assert.Equal(1, page.Count("shopRows()[1].querySelectorAll('.pb-bank-btn')"));
    }

    [Fact]
    public void A_HUD_the_game_draws_again_gets_the_button_back_at_the_next_check()
    {
        var page = AllPlaced(Yard(out _, out _));

        page.Run("pageOf(/CoreUI1/).querySelector('.vertical-tools').remove(); var column = pageOf(/CoreUI1/).body.appendChild(new FakeElement('div')); column.className = 'vertical-tools'");
        page.Poll();

        Assert.True(page.Is("hudButton().parentNode === pageOf(/CoreUI1/).querySelector('.vertical-tools')"));
    }

    [Fact]
    public void Redrawing_the_open_panel_searches_nothing_and_the_root_watch_searches_nothing_either()
    {
        var game = Yard(out _, out _);
        var page = new PageScript();
        page.Run("openHud(); openShop(['Bed', 'Lamp']); settle()");
        page.Open(ViewOf(game));
        game.Add(Lamp, paid: 40);

        page.Run($"searches = 0; window.__slpkgbank.setData({ViewOf(game)}); settle()");

        Assert.Equal(0, page.Number("searches"));
    }

    [Fact]
    public void A_new_view_keeps_the_rows_that_did_not_change_and_draws_the_new_one()
    {
        var game = Yard(out var bed, out var lamp);
        var page = new PageScript();
        page.Open(ViewOf(game));
        page.Run($"window.kept = [panelButton('store', '{bed.Id}').parentNode, panelButton('store', '{lamp.Id}').parentNode, panelButton('takeout', 0).parentNode]");
        var table = game.Add(Table, paid: 90);

        page.Run($"window.__slpkgbank.setData({ViewOf(game)})");

        Assert.True(page.Is($"panelButton('store', '{bed.Id}').parentNode === kept[0] && panelButton('store', '{lamp.Id}').parentNode === kept[1]"));
        Assert.True(page.Is("panelButton('takeout', 0).parentNode === kept[2]"));
        Assert.True(page.Is("kept[0].isConnected"));
        Assert.True(page.Is($"panelButton('store', '{table.Id}')"));
        Assert.Equal("Large1|Medium1|Small1", page.Text("shelfNames(0)"));
        Assert.Equal(3, page.Count("shownRows(0)"));
    }

    [Fact]
    public void A_row_whose_package_changed_is_drawn_again()
    {
        var game = Yard(out var bed, out _);
        var page = new PageScript();
        page.Open(ViewOf(game));
        page.Run($"window.kept = panelButton('store', '{bed.Id}').parentNode");
        game.Home[game.Home.FindIndex(package => package.Id == bed.Id)] = bed with { IsBusy = true };

        page.Run($"window.__slpkgbank.setData({ViewOf(game)})");

        Assert.False(page.Is($"panelButton('store', '{bed.Id}').parentNode === kept"));
        Assert.False(page.Is("kept.isConnected"));
        Assert.True(page.Is($"panelButton('store', '{bed.Id}').disabled"));
        Assert.Equal(2, page.Count("shownRows(0)"));
    }

    [Fact]
    public void Taking_the_last_free_spot_greys_every_take_out_that_was_drawn_before()
    {
        var game = Yard(out _, out _);
        var page = new PageScript();
        page.Open(ViewOf(game));
        game.FreeSpots = 0;

        page.Run($"window.__slpkgbank.setData({ViewOf(game)})");

        Assert.True(page.Is("panelButton('takeout', 0).disabled"));
        Assert.Contains("No free package spot in the yard.", page.Text($"shownText({BankList})"));
    }

    [Fact]
    public void New_words_from_a_switch_of_the_game_language_redraw_the_panel_even_with_the_same_view()
    {
        var view = ViewOf(new FakeGame());
        var page = new PageScript();
        page.Open(view);

        Assert.Contains("No packages in the yard.", page.Text(Panel));

        page.Run(Texts.Words.Script(isChinese: true) + $"window.__slpkgbank.setData({view})");

        Assert.Contains("屋外空地上没有包裹。", page.Text(Panel));
        Assert.DoesNotContain("No packages in the yard.", page.Text(Panel));
    }

    [Fact]
    public void A_click_menu_the_game_draws_again_gets_its_bank_entry_again()
    {
        var game = Yard(out var bed, out _);
        var page = InMenu(game, bed);

        page.Run("openMenu(['Install', 'Return'])");
        page.Poll();

        Assert.True(page.Is("menuBank()"));
        Assert.Equal(3, page.Count("menuEntries()"));
    }

    // ===== UI size (Exiled's Toolkit) =====

    /// <summary>A stand-in for the Toolkit's ExiledUi that records what each mod hands it.</summary>
    private const string FakeUi = "var handed = []; window.ExiledUi = { size: function (el, options) { handed.push({ el: el, options: options }); } }";

    /// <summary>
    /// The mask fills the screen at any zoom, so a panel measured by the mask would never be shrunk to fit; the panel
    /// itself is what must fit. It is handed once, however often the panel opens.
    /// </summary>
    [Fact]
    public void The_panel_is_what_must_fit_the_screen()
    {
        var page = new PageScript();

        page.Run(FakeUi);
        page.Open(ViewOf(Yard(out _, out _)));
        page.Run("window.__slpkgbank.close()");
        page.Open(ViewOf(Yard(out _, out _)));

        Assert.Equal("1", page.Text("handed.length"));
        Assert.Equal("PackageBank", page.Text("handed[0].options.mod"));
        Assert.Equal("pb-root", page.Text("handed[0].el.id"));
        Assert.True(page.Is("handed[0].options.fit === document.querySelector('.pb-win')"));
    }

    /// <summary>With the panel closed a result line is the plugin's Toolkit toast, so the page draws no box of its own.</summary>
    [Fact]
    public void A_result_with_the_panel_closed_draws_nothing_on_the_page()
    {
        var page = new PageScript();

        page.Run("window.__slpkgbank.status('Stored 2 packages')");

        Assert.False(page.Is("document.getElementById('pb-toast')"));
        Assert.False(page.Is("document.body.textContent.indexOf('Stored 2 packages') >= 0"));
    }

    /// <summary>The Toolkit drops a panel taken out of its page, so the panel drawn again in its place must be handed again.</summary>
    [Fact]
    public void A_panel_drawn_again_after_the_page_lost_it_is_handed_again()
    {
        var page = new PageScript();

        page.Run(FakeUi);
        page.Open(ViewOf(Yard(out _, out _)));
        page.Run("document.getElementById('pb-root').remove()");
        page.Open(ViewOf(Yard(out _, out _)));

        Assert.Equal("2", page.Text("handed.length"));
        Assert.True(page.Is("handed[1].el !== handed[0].el && handed[1].el === document.getElementById('pb-root')"));
        Assert.True(page.Is("handed[1].options.fit === document.querySelector('.pb-win')"));
    }

    /// <summary>The Toolkit's UI size script can load after its page API; the panel waits in the list it reads when it starts.</summary>
    [Fact]
    public void Before_the_toolkits_ui_size_has_loaded_the_panel_waits_for_it()
    {
        var page = new PageScript();

        page.Open(ViewOf(Yard(out _, out _)));

        Assert.Equal("1", page.Text("window.__exiledUiWait.length"));
        Assert.Equal("pb-root", page.Text("window.__exiledUiWait[0][0].id"));
        Assert.Equal("PackageBank", page.Text("window.__exiledUiWait[0][1].mod"));
        Assert.True(page.Is("window.__exiledUiWait[0][1].fit === document.querySelector('.pb-win')"));
    }

    // ===== Load order (Exiled's Toolkit's page API) =====

    /// <summary>The plugin sends everything again when the page says it is ready, so the page must say it once it can work.</summary>
    [Fact]
    public void With_the_toolkit_loaded_first_the_page_says_ready_and_shows_its_button()
    {
        var page = new PageScript(isToolkitFirst: true);

        page.Run("openHud()");
        page.Live(true);

        Assert.True(page.HasSaidReady);
        Assert.True(page.Is("hudButton()"));
    }

    /// <summary>
    /// The game can run Package Bank's script before the Toolkit's. Until the Toolkit's arrives the page says nothing,
    /// and then it says it is ready and shows the button and the shop's bank with what the plugin already sent.
    /// </summary>
    [Fact]
    public void With_the_page_loaded_first_it_waits_for_the_toolkit_then_says_ready_and_adds_to_the_hud_and_the_shop()
    {
        var page = new PageScript(isToolkitFirst: false);

        page.Run("openHud(); openShop(['Bed', 'Lamp'])");
        page.Live(true);
        page.Shop(ViewOf(Yard(out _, out _)));

        Assert.False(page.HasSaidReady);
        Assert.False(page.Is("hudButton()"));
        Assert.False(page.Is("shopBank()"));

        page.LoadToolkit();

        Assert.True(page.HasSaidReady);
        Assert.True(page.Is("pageOf(/CoreUI1/).querySelector('.vertical-tools').firstChild === hudButton()"));
        Assert.True(page.Is("shopBankButton(1) && shopBank()"));
    }

    /// <summary>A panel opened before the Toolkit's script ran gets its style and its UI size when the Toolkit arrives.</summary>
    [Fact]
    public void A_panel_opened_before_the_toolkit_loaded_gets_its_style_and_size_when_it_arrives()
    {
        var page = new PageScript(isToolkitFirst: false);

        page.Open(ViewOf(Yard(out _, out _)));

        Assert.True(page.Is("document.getElementById('pb-root')"));
        Assert.False(page.Is("document.getElementById('pb-style')"));
        Assert.False(page.Is("window.__exiledUiWait"));

        page.LoadToolkit();

        Assert.True(page.Is("document.getElementById('pb-style').textContent.indexOf('.pb-win') >= 0"));
        Assert.Equal("pb-root", page.Text("window.__exiledUiWait[0][0].id"));
    }

    [Fact]
    public void Typing_in_the_search_box_asks_for_the_keyboard_and_closing_gives_it_back()
    {
        var page = new PageScript();

        page.Open(ViewOf(Yard(out _, out _)));

        page.Search("bed");

        Assert.Equal(new PageCommand[] { new PageCommand.Focus(true) }, page.Sent.Where(command => command is PageCommand.Focus));

        page.Run("window.__slpkgbank.close()");

        Assert.Equal(new PageCommand[] { new PageCommand.Focus(true), new PageCommand.Focus(false) }, page.Sent.Where(command => command is PageCommand.Focus));
    }
}
