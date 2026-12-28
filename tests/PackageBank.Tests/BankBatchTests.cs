using PackageBank.Core;
using Xunit;
using static PackageBank.Tests.FakeGame;

namespace PackageBank.Tests;

/// <summary>Bank all and Take out all: one package a frame, and what is said at the end.</summary>
public class BankBatchTests
{
    private static readonly BankLimits Defaults = new(IsLimited: true, Large: 1, Medium: 6, Small: 8, Defense: 4);

    private static (BatchResult Result, int Steps) Finish(BankBatch batch, FakeGame game)
    {
        for (var steps = 1; steps < 100; steps++)
        {
            if (batch.Step(game, Defaults) is { } result) return (result, steps);
        }

        throw new InvalidOperationException("the batch never ended");
    }

    [Fact]
    public void Each_step_moves_one_package()
    {
        var game = new FakeGame();
        var ids = new[] { game.Add(Lamp).Id, game.Add(Table).Id, game.Add(Bed).Id };
        var batch = BankBatch.Store(ids);

        Assert.Null(batch.Step(game, Defaults));
        Assert.Equal(2, game.Home.Count);
        Assert.Null(batch.Step(game, Defaults));
        Assert.Equal(new BatchResult(IsTakeOut: false, 3, null), batch.Step(game, Defaults));
        Assert.Empty(game.Home);
    }

    [Fact]
    public void A_package_whose_shelf_is_full_stays_and_the_rest_still_go_in()
    {
        var game = new FakeGame();
        var ids = new[] { game.Add(Bed).Id, game.Add(Bed).Id, game.Add(Bed).Id, game.Add(Lamp).Id };

        var (result, _) = Finish(BankBatch.Store(ids), game);

        Assert.Equal(2, result.Moved);
        Assert.Equal(2, game.Home.Count);
        Assert.Equal("2 packages put in the bank. The bank is full for large packages (1 of 1).", OutcomeMessage.Describe(result, isChinese: false));
    }

    [Fact]
    public void Taking_out_stops_at_the_last_free_spot_and_says_so()
    {
        var game = new FakeGame();
        for (var i = 0; i < 4; i++) BankRun.Store(game, Defaults, game.Add(Lamp).Id);
        game.FreeSpots = 1;

        var (result, steps) = Finish(BankBatch.TakeOut(new long[] { 0, 1, 2, 3 }), game);

        Assert.Equal((1, 2), (result.Moved, steps));
        Assert.Single(game.Home);
        Assert.IsType<BankOutcome.NoSpot>(result.Refused);
        Assert.StartsWith("1 package taken out of the bank. ", OutcomeMessage.Describe(result, isChinese: false));
    }

    [Fact]
    public void Leaving_home_in_the_middle_stops_the_batch()
    {
        var game = new FakeGame();
        var batch = BankBatch.Store(new[] { game.Add(Lamp).Id, game.Add(Lamp).Id, game.Add(Lamp).Id });
        batch.Step(game, Defaults);
        game.IsAway = true;

        Assert.Equal(1, batch.Step(game, Defaults)?.Moved);
    }

    [Fact]
    public void When_nothing_moved_only_the_reason_is_said()
    {
        var game = new FakeGame { FreeSpots = 3 };
        BankRun.Store(game, Defaults, game.Add(Bed).Id);

        var (result, _) = Finish(BankBatch.Store(new[] { game.Add(Bed).Id }), game);

        Assert.Equal("The bank is full for large packages (1 of 1).", OutcomeMessage.Describe(result, isChinese: false));
    }
}
