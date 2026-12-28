using System.Collections.Generic;
using System.Linq;
using ExiledToolkit.Kit;
using ExiledToolkit.Web;

namespace PackageBank.Core;

/// <summary>The words the mod puts on screen: press results and the panel's own labels.</summary>
public static class Texts
{
    private const string Log = "BepInEx/package-bank.log";

    public static readonly Phrase NoGame = new("Load a game first.", "请先载入游戏。");
    public static readonly Phrase NotHome = new("Go home first: your packages are there.", "请先回家：你的包裹在那里。");
    public static readonly Phrase Gone = new("That package is gone.", "这个包裹已经不在了。");
    public static readonly Phrase NotBankable = new("{0} can't go in the bank.", "{0}无法存入仓库。");
    public static readonly Phrase Busy = new("{0} is being moved or installed.", "{0}正在搬运或安装。");

    /// <summary>{0} is the size, {1} the limit.</summary>
    public static readonly Phrase Full = new("The bank is full for {0} packages ({1} of {1}).", "仓库的{0}包裹已存满（{1}/{1}）。");

    public static readonly Phrase Stored = new("{0} put in the bank.", "{0}已存入仓库。");
    public static readonly Counted StoredAll = new(new("{0} package put in the bank.", "{0} 个包裹已存入仓库。"), new("{0} packages put in the bank.", "{0} 个包裹已存入仓库。"));
    public static readonly Counted TakenOutAll = new(new("{0} package taken out of the bank.", "{0} 个包裹已从仓库取出。"), new("{0} packages taken out of the bank.", "{0} 个包裹已从仓库取出。"));
    public static readonly Phrase NoSpot = new("No free package spot at home: install, refund or bank a package first.", "家里没有空的包裹位置：请先安装、退货或存入一个包裹。");
    public static readonly Phrase TakenOut = new("{0} taken out of the bank.", "{0}已从仓库取出。");
    public static readonly Phrase HoldsItems = new("Empty {0} first: it still holds items.", "请先清空{0}：里面还有物品。");

    /// <summary>{1} is the game's reason.</summary>
    public static readonly Phrase Blocked = new("{0} can't be packed up right now: {1}", "{0}现在无法打包：{1}");

    public static readonly Phrase LosesAnimals = new("Take the animals and eggs out of {0} first: packing it up would lose them.", "请先取出{0}里的动物和蛋：打包会让它们消失。");
    public static readonly Phrase LosesUpgrades = new("{0} can't be packed up: its upgrades would be lost.", "{0}无法打包：它的升级会丢失。");
    public static readonly Phrase LosesDogHome = new("{0} is your dog's only doghouse: packing it up would lower the dog's Mood and Intimacy. Place another doghouse first.", "{0}是狗唯一的狗屋：打包会让狗心情变差，亲密下降。请先再放一个狗屋。");
    public static readonly Phrase ManureLeft = new("Your inventory has no room for all the Basic Fertilizer from the manure in {0}, so it stays put. Make room and pack it up again.", "背包放不下{0}里的粪肥清理出的全部基础肥料，所以它留在原地。请腾出空间后再打包。");
    public static readonly Phrase NoRoom = new("No free package spot in the yard, and no room in the bank for {0}.", "屋外空地上没有空的包裹位置，仓库也放不下{0}。");
    public static readonly Phrase PackedUp = new("{0} packed up. Its package is in the yard.", "{0}已打包，包裹在屋外空地上。");
    public static readonly Phrase PackedUpIntoBank = new("{0} packed up into the bank: the yard had no free package spot.", "{0}已打包存入仓库：屋外空地上没有空的包裹位置。");
    public static readonly Phrase LayoutNote = new("Leave Layout to install it.", "退出「布局」后才能安装它。");
    public static readonly Phrase StoryNote = new("The story uses it: install it again if the story gets stuck.", "剧情会用到它：如果剧情卡住，请重新安装。");
    /// <summary>Who a toast is from, on its first line.</summary>
    public static readonly Phrase Source = new("Package Bank", "包裹仓库");

    public static readonly Phrase Failed = new("Package Bank failed, see " + Log + ".", "Package Bank 出错，详见 " + Log + "。");

    public static readonly Phrase Large = new("large", "大型");
    public static readonly Phrase Medium = new("medium", "中型");
    public static readonly Phrase Small = new("small", "小型");
    public static readonly Phrase Story = new("story", "剧情");
    public static readonly Phrase Defense = new("defense", "防御设施");

    /// <summary>The words page.js draws the panel, the HUD button's tip and the shop's bank rows with, by the key it looks them up by.</summary>
    public static readonly IReadOnlyList<(string Key, Phrase Phrase)> Page = new (string, Phrase)[]
    {
        ("title", new("Package Bank", "包裹仓库")),
        ("tip", new("Store packages for later and take them out again", "把包裹存起来，需要时再取出")),
        ("counts", new("{0} in the yard, {1} in the bank", "屋外空地上 {0} 个，仓库中 {1} 个")),
        ("inYard", new("In the yard", "屋外空地上")),
        ("inBankTitle", new("In the bank", "仓库中")),
        ("inBank", new("In the bank ({0})", "仓库中（{0}）")),
        ("bank", new("Bank", "存入")),
        ("takeOut", new("Take out", "取出")),
        ("large", new("Large", "大型")),
        ("medium", new("Medium", "中型")),
        ("small", new("Small", "小型")),
        ("story", new("Story Items", "剧情物品")),
        ("defense", new("Defenses", "防御设施")),
        ("noLimit", new("No limit", "无上限")),
        ("noRefund", new("Not refundable", "不可退货")),
        ("busy", new("Being moved or installed", "正在搬运或安装")),
        ("notBankable", new("Can't be banked", "无法存入")),
        ("full", new("Bank full for this size", "该尺寸已存满")),
        ("shelfFull", new("bank full", "仓库已满")),
        ("noSpot", new("No free package spot", "没有空的包裹位置")),
        ("noSpotNote", new("No free package spot in the yard. Install, refund or bank a package to make room, then take one out.", "屋外空地上没有空的包裹位置。请先安装、退货或存入一个包裹腾出位置，再取出。")),
        ("emptyHome", new("No packages in the yard.", "屋外空地上没有包裹。")),
        ("emptyHomeHint", new("Packages you buy in the build shop land here.", "在建造商店买的包裹会出现在这里。")),
        ("emptyBank", new("The bank is empty.", "仓库是空的。")),
        ("emptyBankHint", new("Press Bank on a package in the yard to store it here.", "在屋外空地的包裹上按「存入」，就能把它存到这里。")),
        ("emptyShelf", new("Nothing from the {0} shelf here.", "这里没有「{0}」类的包裹。")),
        ("find", new("Search packages", "搜索包裹")),
        ("all", new("All", "全部")),
        ("yardCount", new("{0} in the yard", "屋外空地上 {0} 个")),
        ("bankAll", new("Bank all", "全部存入")),
        ("takeAll", new("Take out all", "全部取出")),
        ("noMatch", new("Nothing matches.", "没有匹配项。")),
        ("noDetails", new("A package's details show here.", "这里会显示包裹的详细信息。")),
        ("refund", new("Refund", "退款")),
        ("refundFor", new("Refund {0}", "退款 {0}")),
        ("spot", new("Build spot", "安装位置")),
        ("power", new("Power", "用电")),
        ("perTick", new("{0} per 10 min", "每 10 分钟 {0}")),
        ("storage", new("Storage", "储物")),
        ("slots", new("{0} slots", "{0} 格")),
        ("color", new("Color", "颜色")),
        ("look", new("Look", "外观")),
        ("escClose", new("Esc to close", "按 Esc 关闭")),
        ("packUp", new("Pack up", "打包")),
        ("holdsItems", new("Empty it first: it still holds items", "请先清空：里面还有物品")),
        ("losesAnimals", new("Take the animals and eggs out first", "请先取出动物和蛋")),
        ("losesUpgrades", new("Its upgrades would be lost", "它的升级会丢失")),
        ("losesDogHome", new("Your dog's only doghouse: place another one first", "这是狗唯一的狗屋：请先再放一个")),
        ("noRoom", new("No free package spot, and no room in the bank", "没有空的包裹位置，仓库也放不下")),
        ("packToBank", new("Goes into the bank: the yard has no free package spot", "将存入仓库：屋外空地上没有空的包裹位置")),
        ("storyWarn", new("The story uses this. Install it again if the story gets stuck.", "剧情会用到它。如果剧情卡住，请重新安装。")),
    };

    /// <summary>The panel's lines that change with a count. page.js passes the count first, as {0}.</summary>
    public static readonly (string Name, Counted Counted)[] PageCounts =
    {
        ("spotsFree", new(new("{0} free package spot in the yard", "屋外空地上有 {0} 个空的包裹位置"), new("{0} free package spots in the yard", "屋外空地上有 {0} 个空的包裹位置"))),
    };

    /// <summary>The panel's words in the game's language, as the statement that hands them to page.js before every call.</summary>
    public static readonly PageWords Words = new("window.__slpkgbankWords", Page, PageCounts);

    public static IReadOnlyList<Phrase> All { get; } = Collect();

    public static Phrase SizeName(PackageSize size) => size switch
    {
        PackageSize.Large => Large,
        PackageSize.Medium => Medium,
        PackageSize.Small => Small,
        PackageSize.Defense => Defense,
        _ => Story,
    };

    private static List<Phrase> Collect()
    {
        var all = new List<Phrase> { NoGame, NotHome, Gone, NotBankable, Busy, Full, Stored, NoSpot, TakenOut, HoldsItems, Blocked, LosesAnimals, LosesUpgrades, LosesDogHome, ManureLeft, NoRoom, PackedUp, PackedUpIntoBank, LayoutNote, StoryNote, Failed, Large, Medium, Small, Story, Defense };

        all.AddRange(new[] { StoredAll.One, StoredAll.Many, TakenOutAll.One, TakenOutAll.Many });
        all.AddRange(Page.Select(word => word.Phrase));

        return all;
    }
}

/// <summary>A press result as the line the player reads.</summary>
public static class OutcomeMessage
{
    public static string Describe(BankOutcome outcome, bool isChinese) => outcome switch
    {
        BankOutcome.NoGame => Texts.NoGame.Pick(isChinese),
        BankOutcome.NotHome => Texts.NotHome.Pick(isChinese),
        BankOutcome.Gone => Texts.Gone.Pick(isChinese),
        BankOutcome.NotBankable notBankable => Texts.NotBankable.Say(isChinese, notBankable.Name),
        BankOutcome.Busy busy => Texts.Busy.Say(isChinese, busy.Name),
        BankOutcome.Full full => Texts.Full.Say(isChinese, Texts.SizeName(full.Size).Pick(isChinese), full.Capacity),
        BankOutcome.Stored stored => Texts.Stored.Say(isChinese, stored.Name),
        BankOutcome.NoSpot => Texts.NoSpot.Pick(isChinese),
        BankOutcome.TakenOut takenOut => Texts.TakenOut.Say(isChinese, takenOut.Name),
        BankOutcome.HoldsItems holds => Texts.HoldsItems.Say(isChinese, holds.Name),
        BankOutcome.Blocked blocked => Texts.Blocked.Say(isChinese, blocked.Name, blocked.Reason),
        BankOutcome.WouldLose lose => LossLine(lose.Loss).Say(isChinese, lose.Name),
        BankOutcome.ManureLeft manure => Texts.ManureLeft.Say(isChinese, manure.Name),
        BankOutcome.NoRoom noRoom => Texts.NoRoom.Say(isChinese, noRoom.Name),
        BankOutcome.PackedUp packed => PackedUp(packed, isChinese),
        BankOutcome.Failed => Texts.Failed.Pick(isChinese),
        _ => Texts.Failed.Pick(isChinese),
    };

    /// <summary>How many packages a batch moved, then the first reason one stayed where it was.</summary>
    public static string Describe(BatchResult result, bool isChinese)
    {
        var lines = new List<string>();

        if (result.Moved > 0) lines.Add((result.IsTakeOut ? Texts.TakenOutAll : Texts.StoredAll).Say(isChinese, result.Moved));
        if (result.Refused is { } refused) lines.Add(Describe(refused, isChinese));

        return JoinTexts.Sentences(isChinese, lines);
    }

    private static Phrase LossLine(PieceLoss loss) => loss switch
    {
        PieceLoss.Animals => Texts.LosesAnimals,
        PieceLoss.Upgrades => Texts.LosesUpgrades,
        _ => Texts.LosesDogHome,
    };

    private static string PackedUp(BankOutcome.PackedUp packed, bool isChinese)
    {
        var line = (packed.IsIntoBank ? Texts.PackedUpIntoBank : Texts.PackedUp).Say(isChinese, packed.Name);

        // The game ignores clicks on yard packages while its Layout screen is open, so the new package looks dead there.
        if (packed.IsInLayout) line = Join(line, Texts.LayoutNote, isChinese);
        if (packed.IsStory) line = Join(line, Texts.StoryNote, isChinese);

        return line;
    }

    private static string Join(string line, Phrase note, bool isChinese) => JoinTexts.Sentences(isChinese, new[] { line, note.Pick(isChinese) });
}
