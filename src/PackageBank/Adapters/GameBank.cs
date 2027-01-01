using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ExiledToolkit.Game;
using ExiledToolkit.Web;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using PackageBank.Core;

namespace PackageBank.Adapters;

/// <summary>
/// The game's side of the bank. Yard packages are read off the home's build component (which yard spot holds which
/// package, and what the shop was paid for it); the bank itself is kept in the save's own counters, so it saves and
/// loads with the game. Taking a package out goes through the same calls the build shop's Buy makes. Each call fails
/// soft: an exception is logged once per kind of call and answered as "nothing happened".
/// </summary>
internal sealed class GameBank : IBankGame
{
    private const string TakeOutReason = "packagebank";

    /// <summary>The pet species the doghouse penalty is for (Config_Pet: 1 is the cat, 2 the dog).</summary>
    private const int DogSpecies = 2;

    /// <summary>What the coop's Clean All button sends Furniture.OnHusbandryCleanDung: the manure on the floor and in the trough.</summary>
    private const int AllManure = -3;

    private static readonly Comparison<HomeSpot> ById = (a, b) => a.Id.CompareTo(b.Id);

    private readonly HashSet<int> _giftsWatched = new();
    private readonly Action<string> _log;
    private readonly GameShop _shop;
    private readonly HomeFixtures _fixtures;
    private readonly PackageBoxes _boxes;
    private readonly HashSet<string> _reportedFailures = new();
    private readonly KeyedMemo<(IntPtr Config, bool IsChinese, bool HasIcons), FurnitureInfo> _furniture;
    private readonly Task<(IconIndex Icons, string Note)> _iconScan;
    private readonly List<HomeSpot> _spots = new();
    private readonly List<Installing> _installing = new();

    private IconIndex? _icons;
    private IReadOnlySet<int>? _storyFurniture;
    private IntPtr _storyConfig;
    private ConfigManager? _describing;

    private (IntPtr Agents, IntPtr Map, int Version, int Count) _spotsStamp;
    private bool _hasSpots;
    private (IntPtr Dict, int Version, int Count) _contentsStamp;
    private BankContents? _contents;
    private long _contentsGeneration;
    private long _failedPrint;

    private bool _isLoadPending;

    private int _loggedHomeCount = -1;
    private string? _loggedNotReady;
    private int _loggedNotReadyMode;

    public GameBank(GameShop shop, Action<string> log)
    {
        _shop = shop;
        _log = log;
        _fixtures = new HomeFixtures(log);
        _boxes = new PackageBoxes(log);
        _furniture = new KeyedMemo<(IntPtr, bool, bool), FurnitureInfo>(Describe);
        _iconScan = WebIcons.StartScan();
    }

    public BankState State()
    {
        var isChinese = GameLanguage.IsChinese();

        try
        {
            return ReadState(isChinese);
        }
        catch (Exception ex)
        {
            ReportOnce("read", ex);

            return new BankState(BankPlace.NoGame, IsShopOpen: false, Menu: null, isChinese);
        }
    }

    public long Print()
    {
        try
        {
            return ReadPrint();
        }
        catch (Exception ex)
        {
            ReportOnce("print", ex);

            // A print that cannot be read never matches, so the bank is read the old way, every refresh.
            return --_failedPrint;
        }
    }

    public BankRead Read()
    {
        try
        {
            return ReadBank();
        }
        catch (Exception ex)
        {
            ReportOnce("read", ex);

            return new BankRead.NoGame();
        }
    }

    /// <summary>
    /// The entry is written before the package leaves the yard. If the removal throws, the entry is taken back out only
    /// while the package is still in the yard, so a failure can neither lose the package nor leave it in both places. A
    /// bought package also leaves the build shop's list when that shop is open.
    /// </summary>
    public bool Store(HomePackage package, BankEntry entry, int? shopIndex)
    {
        var counters = Counters();
        var build = Build();

        if (counters == null || build == null) return false;

        WriteEntry(counters, entry);

        try
        {
            build.DestroyBagFurniture(package.Id);

            if (package.IsPurchased) build.RemovePurchased(package.Id);
        }
        catch (Exception ex)
        {
            ReportOnce("store", ex);

            if (build.PackagePointMap.ContainsKey(package.Id))
            {
                ClearEntry(counters, entry.Slot);

                return false;
            }

            _log($"{package.Name} left the yard before the error, so it stays banked");
        }

        _log($"banked {package.Name} (furniture {package.ConfigId}, package {package.Id}) into slot {entry.Slot}");
        counters.Remove(PackageLooks.Key(package.Id));

        try
        {
            GameMenu.CloseIfOn(package.Id);
        }
        catch (Exception ex)
        {
            ReportOnce("close the click menu", ex);
        }

        if (package.IsPurchased) _shop.Banked(shopIndex, package.ConfigId, package.Paid, SlotTypeOf(package.ConfigId));

        _shop.Recount(build);

        return true;
    }

    /// <summary>
    /// Puts the package on the free yard spot nearest the player, as the build shop's Buy does, and clears its entry the
    /// moment it is in the yard, so a later error cannot let a second press make a copy. Then gives back its shop
    /// record (so the shop's Refund still pays the same) and its color.
    /// </summary>
    public long TakeOut(BankEntry entry)
    {
        try
        {
            var game = LoadedGame();
            var counters = Counters();

            if (game == null) return NotTakenOut(entry, "no game is loaded");
            if (counters == null) return NotTakenOut(entry, "the bank's save record was not found");

            var (_, config, agents, role) = game.Value;
            var build = AgentTools.GetAgentComponent<BuildComponent>(role);

            if (build == null) return NotTakenOut(entry, "the player's build component was not found");

            build.ReconcilePackagePoints(TakeOutReason);

            if (build.GetFreePackagePointCount() <= 0) return NotTakenOut(entry, "the yard has no free spot");

            _boxes.Ensure(config);

            var id = build.CreateBagFurniture(entry.ConfigId, PositionOf(role), false, 0);

            if (id == 0) return NotTakenOut(entry, "the game made no package for it (it may have no package model)");

            ClearEntry(counters, entry.Slot);
            _log($"took slot {entry.Slot} (furniture {entry.ConfigId}) out as package {id}");

            if (entry.IsPurchased)
            {
                try
                {
                    build.AddPurchased(id, entry.Source, entry.Paid);
                }
                catch (Exception ex)
                {
                    ReportOnce("give back the shop record", ex);
                }
            }

            try
            {
                Dye(agents, id, entry.Dye);
            }
            catch (Exception ex)
            {
                ReportOnce("give back the color", ex);
            }

            if (entry.Skin != 0) counters[PackageLooks.Key(id)] = entry.Skin;

            if (entry.IsPurchased) _shop.TakenOut(entry.ConfigId, entry.Paid, NameOf(config, entry.ConfigId), Row(config, entry.ConfigId));

            _shop.Recount(build);

            return id;
        }
        catch (Exception ex)
        {
            ReportOnce("take out", ex);

            return 0;
        }
    }

    /// <summary>
    /// Makes the package first, on the free yard spot nearest the player as Take out does, then takes the piece down the
    /// way the pawn shop does (power, story and tray clean-up, no materials back). A piece that will not come down takes
    /// its new package with it, so a failure can neither lose the piece nor copy it. The package is then marked as bought
    /// at the piece's refund price (PackageModels.RefundPaid), which the game's Refund pays.
    /// </summary>
    public bool PackUp(PlacedPiece piece)
    {
        try
        {
            var game = LoadedGame();

            if (game == null) return Refused(piece, "no game is loaded");

            var (_, config, agents, role) = game.Value;
            var build = AgentTools.GetAgentComponent<BuildComponent>(role);
            var furniture = PlacedFurniture(agents, piece.Id);

            if (build == null) return Refused(piece, "the player's build component was not found");
            if (furniture == null) return Refused(piece, "it is no longer standing");

            build.ReconcilePackagePoints(TakeOutReason);

            if (build.GetFreePackagePointCount() <= 0) return Refused(piece, "the yard has no free spot");

            _boxes.Ensure(config);

            var id = build.CreateBagFurniture(piece.ConfigId, PositionOf(role), false, 0);

            if (id == 0) return Refused(piece, "the game made no package for it (it may have no package model)");

            if (!TakeDown(agents, furniture, piece))
            {
                Undo(piece, "remove the new package", () => build.DestroyBagFurniture(id));

                return false;
            }

            _log($"packed up {piece.Name} (furniture {piece.ConfigId}, piece {piece.Id}) as package {id}");
            Step("mark the package refundable", () => build.AddPurchased(id, 0, piece.Paid));
            Step("give back the color", () => Dye(agents, id, piece.Dye));
            Step("keep the look", () => KeepLook(id, piece.Skin));
            AfterPackUp(build, piece);

            return true;
        }
        catch (Exception ex)
        {
            ReportOnce("pack up", ex);

            return false;
        }
    }

    /// <summary>
    /// For Uninstall prep: packs a piece into a yard package the way Pack up does, unless it still holds items or the
    /// game will not take it down right now. Null once packed, else the reason it was not.
    /// </summary>
    public string? PackUpForUninstall(long id)
    {
        var game = LoadedGame();

        if (game == null) return "no game loaded";

        var (_, config, agents, _) = game.Value;
        var furniture = PlacedFurniture(agents, id);

        if (furniture == null) return "the piece was not found";

        var configId = furniture.AgentConfigId;
        var row = Row(config, configId);

        if (row != null && HoldsItems(furniture, row)) return "it still holds items";
        if (BlockOf(furniture) is { } block) return block.Length > 0 ? block : "the game will not take it down right now";
        if (LossOf(furniture) is { } loss) return LossReason(loss);

        // No look goes with it: the package is for the game without the mod, which keeps no look on a package.
        var piece = new PlacedPiece(id, configId, NameOf(config, configId), Size: null, furniture._DyeSlot_k__BackingField, HoldsItems: false, Block: null, IsStory: false, Paid: RefundPaid(row), Manure: ManureOf(furniture));

        if (piece.Manure > 0 && !GiveBackManure(piece)) return "the player's inventory has no room for its manure";

        return PackUp(piece) ? null : "no free spot in the yard, or it would not come down";
    }

    /// <summary>The entry is written before the piece comes down, and taken back out only while the piece still stands.</summary>
    public bool PackUpIntoBank(PlacedPiece piece, BankEntry entry)
    {
        try
        {
            var game = LoadedGame();
            var counters = Counters();

            if (game == null) return Refused(piece, "no game is loaded");
            if (counters == null) return Refused(piece, "the bank's save record was not found");

            var (_, _, agents, role) = game.Value;
            var build = AgentTools.GetAgentComponent<BuildComponent>(role);
            var furniture = PlacedFurniture(agents, piece.Id);

            if (build == null) return Refused(piece, "the player's build component was not found");
            if (furniture == null) return Refused(piece, "it is no longer standing");

            WriteEntry(counters, entry);

            if (!TakeDown(agents, furniture, piece))
            {
                Undo(piece, "clear the new bank entry", () => ClearEntry(counters, entry.Slot));

                return false;
            }

            _log($"packed up {piece.Name} (furniture {piece.ConfigId}, piece {piece.Id}) into slot {entry.Slot}");
            AfterPackUp(build, piece);

            return true;
        }
        catch (Exception ex)
        {
            ReportOnce("pack up into the bank", ex);

            return false;
        }
    }

    /// <summary>True once the piece is gone, even when the game threw part way through taking it down.</summary>
    private bool TakeDown(AgentManager agents, Furniture furniture, PlacedPiece piece)
    {
        try
        {
            AE_DisableFurniture.DemolishFurniture(furniture);
        }
        catch (Exception ex)
        {
            ReportOnce("take the furniture down", ex);
        }

        // The game hides the piece before it drops it from the agent list, so a throw in between leaves it hidden but
        // still in the world and the save. Finish the removal the game started; only a dropped piece counts as gone.
        if (agents.GetAgent(piece.Id) != null && PlacedFurniture(agents, piece.Id) == null)
            Step("finish taking the furniture down", () => agents.RemoveFurniture(piece.Id));

        var isGone = agents.GetAgent(piece.Id) == null;

        if (!isGone) _log($"{piece.Name} (piece {piece.Id}) did not come down, so nothing was packed");

        return isGone;
    }

    /// <summary>Why Take out left an entry in the bank. Logged every time, like Refused.</summary>
    private long NotTakenOut(BankEntry entry, string reason)
    {
        _log($"could not take slot {entry.Slot} (furniture {entry.ConfigId}) out: {reason}");

        return 0;
    }

    /// <summary>Why Pack up left a piece standing. Logged every time: it is rare, and the toast points the player here.</summary>
    private bool Refused(PlacedPiece piece, string reason)
    {
        _log($"could not pack up {piece.Name} (furniture {piece.ConfigId}, piece {piece.Id}): {reason}");

        return false;
    }

    /// <summary>A failed undo leaves the piece standing and its package too, so it is logged every time, not once.</summary>
    private void Undo(PlacedPiece piece, string operation, Action undo)
    {
        try
        {
            undo();
        }
        catch (Exception ex)
        {
            _log($"could not {operation} after {piece.Name} (piece {piece.Id}) stayed up, so there may be two of it: {ex}");
        }
    }

    /// <summary>The piece is already a package by now: the click menu on it is shut and the shop counts again.</summary>
    private void AfterPackUp(BuildComponent build, PlacedPiece piece)
    {
        Step("close the click menu", () => GameMenu.CloseIfOn(piece.Id));
        _shop.Recount(build);
    }

    /// <summary>A step that only finishes what is already done, so it fails on its own and is logged once per kind.</summary>
    private void Step(string operation, Action step)
    {
        try
        {
            step();
        }
        catch (Exception ex)
        {
            ReportOnce(operation, ex);
        }
    }

    private void Dye(AgentManager agents, long id, int dye)
    {
        var bag = agents.GetAgent(id)?.TryCast<BagFurniture>();

        if (bag == null)
        {
            _log($"package {id} was not found to give back its color");

            return;
        }

        bag.DyeSlot = dye;
    }

    /// <summary>The game keeps no look on a package, so the save's counters hold it until the package is installed.</summary>
    private void KeepLook(long packageId, int skin)
    {
        if (skin == 0) return;

        var counters = Counters();

        if (counters == null)
        {
            _log($"package {packageId} lost its look: the bank's save record was not found");

            return;
        }

        counters[PackageLooks.Key(packageId)] = skin;
    }

    /// <summary>
    /// Does what the coop's Clean All button does (Furniture.OnHusbandryCleanDung): one manure at a time into the player's
    /// inventory, from the floor and then the trough, until it is empty or one does not fit. When one does not fit, the
    /// game shows its own "inventory is full" text and the rest stays in the coop.
    /// </summary>
    public bool GiveBackManure(PlacedPiece piece)
    {
        try
        {
            var agents = LoadedGame()?.Agents;
            var furniture = agents == null ? null : PlacedFurniture(agents, piece.Id);
            var husbandry = furniture == null ? null : AgentTools.GetAgentComponent<HusbandryComponent>(furniture);

            // With the coop gone there is no manure to move, and Pack up says why it stopped.
            if (furniture == null || husbandry == null) return true;

            furniture.OnHusbandryCleanDung(AllManure);

            var left = husbandry.Dung + husbandry.TroughDung;

            _log(left > 0
                ? $"{piece.Name} (piece {piece.Id}) still has {left} manure: the player's inventory is full, so it stays put"
                : $"gave the player the {piece.Manure} manure in {piece.Name} (piece {piece.Id})");

            return left <= 0;
        }
        catch (Exception ex)
        {
            ReportOnce("give back the manure", ex);

            return false;
        }
    }

    /// <summary>The manure on the floor and in the trough, which the game throws away when the coop comes down.</summary>
    private static int ManureOf(Furniture furniture)
    {
        var husbandry = AgentTools.GetAgentComponent<HusbandryComponent>(furniture);

        return husbandry == null ? 0 : Math.Max(0, husbandry.Dung) + Math.Max(0, husbandry.TroughDung);
    }

    /// <summary>
    /// Writes an entry another mod deposits, straight into the save's counters, and has the shop count again. False with
    /// no save loaded.
    /// </summary>
    public bool Deposit(BankEntry entry)
    {
        var counters = Counters();

        if (counters == null) return false;

        WriteEntry(counters, entry);

        if (Build() is { } build) _shop.Recount(build);

        return true;
    }

    /// <summary>The bank's entries, empty with no save loaded. Cheap: the counters are read again only when they changed.</summary>
    public IReadOnlyList<BankEntry> Entries()
    {
        var counters = Counters();

        return counters == null ? Array.Empty<BankEntry>() : Contents(counters).Entries;
    }

    /// <summary>How many yard package spots are empty, 0 with no game loaded.</summary>
    public int FreeSpots() => Build()?.GetFreePackagePointCount() ?? 0;

    /// <summary>Where the player is and which screens are open, with no read of the yard or the bank.</summary>
    private BankState ReadState(bool isChinese)
    {
        var game = LoadedGame();

        if (game == null) return NotReady(BankPlace.NoGame, "no game loaded", isChinese);

        var (world, config, agents, role) = game.Value;
        var mode = world.GameModeKey;

        if (mode == GameMode.Explore) return NotReady(BankPlace.Away, "on an expedition", isChinese);
        if (mode != GameMode.Default) return NotReady(BankPlace.NoGame, "game mode", isChinese, (int)mode);

        var build = AgentTools.GetAgentComponent<BuildComponent>(role);
        var counters = Counters();

        if (build == null) return NotReady(BankPlace.NoGame, "the character has no build component", isChinese);
        if (counters == null) return NotReady(BankPlace.NoGame, "the save's counters are missing", isChinese);

        _loggedNotReady = null;
        RepairFixtures(config, agents, role, build, counters);

        return new BankState(BankPlace.Home, _shop.IsOpen(), MenuOpenOn(), isChinese);
    }

    /// <summary>
    /// Once per loaded save: a fixture an older Pack up took (the basement entrance) goes back where the game puts it.
    /// This runs on every refresh, window shut or not. A save that was already checked, or a player away from home,
    /// returns before the bank's entries are read: that read walks all of the save's counters whenever any of them changed.
    /// </summary>
    private void RepairFixtures(ConfigManager config, AgentManager agents, LeadingRole role, BuildComponent build, Il2CppSystem.Collections.Generic.Dictionary<string, int> counters)
    {
        try
        {
            if (_fixtures.IsChecked(agents) || !HomeFixtures.IsAtHome(config, role)) return;
        }
        catch (Exception ex)
        {
            ReportOnce("set the home's fixtures down again", ex);

            return;
        }

        RepairFixturesOnce(config, agents, role, build, counters);
    }

    /// <summary>Kept apart from RepairFixtures: its lambdas capture the parameters, and C# makes that closure as the method starts.</summary>
    private void RepairFixturesOnce(ConfigManager config, AgentManager agents, LeadingRole role, BuildComponent build, Il2CppSystem.Collections.Generic.Dictionary<string, int> counters)
    {
        try
        {
            if (_fixtures.RepairOnce(config, agents, role, build, Contents(counters).Entries, slot => ClearEntry(counters, slot), id => NameOf(config, id))) _shop.Recount(build);
        }
        catch (Exception ex)
        {
            ReportOnce("set the home's fixtures down again", ex);
        }
    }

    /// <summary>
    /// Before a save loads: the pieces with no package in the game get their box, so a saved package of one shows. The
    /// kept looks wait for the game to give the packages their new ids (AfterLoad).
    /// </summary>
    public void BeforeLoad()
    {
        _isLoadPending = true;

        try
        {
            if (GameSingleton.Existing<ConfigManager>() is { } config) _boxes.Ensure(config);
        }
        catch (Exception ex)
        {
            ReportOnce("give the pieces with no package a box", ex);
        }
    }

    /// <summary>
    /// Every load gives each package a new id, and BuildComponent.LoadGame moves the yard list to the new ids through the
    /// load's map (old id to new). The kept looks move the same way, right after it, and a look whose package is no longer
    /// in the yard (refunded, dismantled) is dropped. Once per load: the leading role's build component is the only one.
    /// </summary>
    public void AfterLoad(BuildComponent build, Il2CppSystem.Collections.Generic.Dictionary<long, long>? map)
    {
        if (!_isLoadPending) return;

        _isLoadPending = false;

        try
        {
            var counters = Counters();

            if (counters == null || map == null) return;

            var looks = Contents(counters).Looks;

            if (looks.Count == 0) return;

            var moved = PackageLooks.AfterLoad(looks, NewIds(map, looks.Keys), YardIds(build));

            foreach (var id in looks.Keys) counters.Remove(PackageLooks.Key(id));
            foreach (var (id, skin) in moved) counters[PackageLooks.Key(id)] = skin;

            _log($"{moved.Count} kept looks moved to their packages' new ids, {looks.Count - moved.Count} dropped");
        }
        catch (Exception ex)
        {
            ReportOnce("move the kept looks to the new package ids", ex);
        }
    }

    private static Dictionary<long, long> NewIds(Il2CppSystem.Collections.Generic.Dictionary<long, long> map, IEnumerable<long> oldIds)
    {
        var newIds = new Dictionary<long, long>();

        foreach (var oldId in oldIds)
        {
            if (map.TryGetValue(oldId, out var newId)) newIds[oldId] = newId;
        }

        return newIds;
    }

    private static HashSet<long> YardIds(BuildComponent build)
    {
        var yard = new HashSet<long>();
        var points = build._PackagePointMap_k__BackingField;

        if (points == null) return yard;

        foreach (var point in points) yard.Add(point.Key);

        return yard;
    }

    /// <summary>
    /// Before the game installs a package (AE_InstallBagFurniture.Run): notes where each package with a kept look would
    /// go and as what, since the package is gone once the piece stands.
    /// </summary>
    public void BeforeInstall()
    {
        _installing.Clear();

        try
        {
            var counters = Counters();
            var world = GameSingleton.Existing<BattleLogicWorld>();
            var agents = world?._AgentManager;
            var plans = world?._InstallPlanManager;

            if (counters == null || agents == null || plans == null) return;

            foreach (var (id, skin) in Contents(counters).Looks)
            {
                var bag = agents.GetAgent(id)?.TryCast<BagFurniture>();

                if (bag != null) _installing.Add(new Installing(id, bag._FurnitureConfigId_k__BackingField, plans.GetInstallTargetNode(id) ?? "", skin));
            }
        }
        catch (Exception ex)
        {
            _installing.Clear();
            ReportOnce("note the looks of the packages being installed", ex);
        }
    }

    /// <summary>
    /// After the install: the package that is gone now stands on its spot as a new piece, and gets its look back the way
    /// the game's look picker gives one (Furniture.SetSkinId, only with a look the player still has for that piece).
    /// </summary>
    public void AfterInstall()
    {
        if (_installing.Count == 0) return;

        try
        {
            var counters = Counters();
            var world = GameSingleton.Existing<BattleLogicWorld>();
            var agents = world?._AgentManager;

            if (counters == null || agents == null || world == null) return;

            foreach (var installed in _installing)
            {
                if (agents.GetAgent(installed.BagId) != null) continue;

                counters.Remove(PackageLooks.Key(installed.BagId));
                GiveLook(world, agents, installed);
            }
        }
        catch (Exception ex)
        {
            ReportOnce("give an installed piece its look back", ex);
        }
        finally
        {
            _installing.Clear();
        }
    }

    private void GiveLook(BattleLogicWorld world, AgentManager agents, Installing installed)
    {
        var piece = InstalledOn(agents, installed.Node, installed.ConfigId);
        var owned = world._FurnitureSkinManager?.GetAvailableSkins(installed.ConfigId);

        if (piece == null)
        {
            _log($"package {installed.BagId} was installed, but its piece was not found on {installed.Node} to give its look back");

            return;
        }

        if (owned == null || !owned.Contains(installed.Skin))
        {
            _log($"piece {piece.InstanceId} stands without its look {installed.Skin}: the player no longer has that look for furniture {installed.ConfigId}");

            return;
        }

        piece.SetSkinId(installed.Skin, false);
        _log($"package {installed.BagId} stands as piece {piece.InstanceId} with its look {installed.Skin} back");
    }

    /// <summary>The newest piece of that furniture on that spot: AE_InstallBagFurniture.Run names the spot after the install node.</summary>
    private static Furniture? InstalledOn(AgentManager agents, string node, int configId)
    {
        Furniture? newest = null;
        var all = agents.GetAllFurnitures();

        if (all == null || node.Length == 0) return null;

        foreach (var furniture in all)
        {
            if (furniture == null || furniture.AgentConfigId != configId) continue;
            if (AgentTools.GetAgentComponent<SlotComponent>(furniture)?._SlotName_k__BackingField != node) continue;
            if (newest == null || furniture.InstanceId > newest.InstanceId) newest = furniture;
        }

        return newest;
    }

    /// <summary>
    /// For Uninstall prep, from the spots pass at home: the boxed pieces in a yard package or the bank go back where they
    /// stood. Blocked are those whose place a piece still stands on.
    /// </summary>
    public void SetDownBoxed(IReadOnlySet<int> blocked)
    {
        try
        {
            var game = LoadedGame();
            var counters = Counters();

            if (game == null || counters == null) return;

            var (_, config, agents, role) = game.Value;
            var build = AgentTools.GetAgentComponent<BuildComponent>(role);

            if (build == null || !HomeFixtures.IsAtHome(config, role)) return;

            _boxes.Ensure(config);

            if (_fixtures.SetDownBoxed(config, agents, build, Contents(counters).Entries, slot => ClearEntry(counters, slot), id => NameOf(config, id), _boxes.Boxed, blocked) == true) _shop.Recount(build);
        }
        catch (Exception ex)
        {
            ReportOnce("set the boxed pieces down for Uninstall prep", ex);
        }
    }

    /// <summary>After a settings change, Uninstall prep logs again the pieces it could not set down.</summary>
    public void ForgetKept() => _fixtures.ResetKept();

    /// <summary>
    /// Cheat Menu's repair button: the same check as on load, run now, at home only. Says what it set down again, or
    /// that nothing needed fixing.
    /// </summary>
    public string RepairFixturesNow()
    {
        var game = LoadedGame();

        if (game == null) return "load a save first";

        var (world, config, agents, role) = game.Value;
        var build = AgentTools.GetAgentComponent<BuildComponent>(role);
        var counters = Counters();

        if (build == null || counters == null) return "load a save first";
        if (world.GameModeKey != GameMode.Default || !HomeFixtures.IsAtHome(config, role)) return "go home first: the repair only works at home";

        HomeFixtures.Outcome? outcome;

        try
        {
            outcome = _fixtures.Repair(config, agents, build, Contents(counters).Entries, slot => ClearEntry(counters, slot), id => NameOf(config, id));
        }
        catch (Exception ex)
        {
            _log($"the repair button failed: {ex}");

            return "the repair failed, see the Package Bank log";
        }

        if (outcome == null) return "the save is still loading, try again in a moment";
        if (outcome.SetDown.Count > 0) _shop.Recount(build);

        return FixtureRepair.Describe(outcome.SetDown, outcome.Kept);
    }

    /// <summary>
    /// Everything Read draws from, as stamps rather than values: the loaded game's objects (a new save makes new ones),
    /// the bank's counters (re-read only when the counters changed, and counted as changed only when the bank's own
    /// entries did), the yard's spot map and purchase maps, each yard package's shown flag and color, the free spot
    /// count, the shop's list,
    /// the click menu and the icons arriving. A changed dictionary always has a new version: the game bumps it on every
    /// add, overwrite and removal.
    /// </summary>
    private long ReadPrint()
    {
        var game = LoadedGame();

        if (game == null) return 0;

        var (world, config, agents, role) = game.Value;
        var build = AgentTools.GetAgentComponent<BuildComponent>(role);
        var counters = Counters();

        if (build == null || counters == null) return 0;

        var print = new ChangePrint();
        var points = build._PackagePointMap_k__BackingField;

        print.Add(world.Pointer.ToInt64());
        print.Add(config.Pointer.ToInt64());
        print.Add(agents.Pointer.ToInt64());
        Contents(counters);
        print.Add(_contentsGeneration);
        AddStamp(ref print, points);
        AddStamp(ref print, build._PurchaseSourceMap_k__BackingField);
        AddStamp(ref print, build._PurchasePaidMap_k__BackingField);

        if (points != null)
        {
            foreach (var spot in Spots(agents, points))
            {
                print.Add(spot.Bag._IsShow_k__BackingField);
                print.Add(spot.Bag._DyeSlot_k__BackingField);
            }
        }

        // The free spot count goes in as itself: the home can gain spots with no package moving.
        print.Add(build.GetFreePackagePointCount());
        print.Add(_shop.Print());
        print.Add((int)MathF.Round(LeadingRole.GetFurnitureBuyDiscountRatio() * 1000f));

        foreach (var gift in _giftsWatched) print.Add(BagFurniture.HasFullPurchaseGiftInBag(gift, role.InstanceId));

        var menuOn = MenuOpenOn();

        print.Add(menuOn ?? 0);
        // A placed piece's contents, power and plant change with nothing above moving, so the piece itself goes in.
        print.Add(PieceOf(config, agents, (config.Pointer, GameLanguage.IsChinese(), Icons() != null), menuOn)?.GetHashCode() ?? 0);
        print.Add(Icons() != null);

        return print.Value;
    }

    private static void AddStamp<TKey, TValue>(ref ChangePrint print, Il2CppSystem.Collections.Generic.Dictionary<TKey, TValue>? map)
    {
        if (map == null)
        {
            print.Add(0L);

            return;
        }

        print.Add(map.Pointer.ToInt64());
        print.Add(map._version);
        print.Add(map.Count);
    }

    private BankRead ReadBank()
    {
        var game = LoadedGame();

        if (game == null) return new BankRead.NoGame();

        var (world, config, agents, role) = game.Value;
        var mode = world.GameModeKey;

        if (mode == GameMode.Explore) return new BankRead.Away();
        if (mode != GameMode.Default) return new BankRead.NoGame();

        var build = AgentTools.GetAgentComponent<BuildComponent>(role);
        var counters = Counters();

        if (build == null || counters == null) return new BankRead.NoGame();

        var contents = Contents(counters);
        var scope = (config.Pointer, GameLanguage.IsChinese(), Icons() != null);
        var shop = new ShopTerms(LeadingRole.GetFurnitureBuyDiscountRatio(), role.InstanceId);
        var facts = new Dictionary<int, PackageFacts>();
        var home = ReadHome(config, agents, build, scope, contents.Looks, shop, facts);
        var banked = new List<BankedPackage>(contents.Entries.Count);

        foreach (var entry in contents.Entries)
        {
            var info = Info(config, scope, entry.ConfigId);

            NoteFacts(facts, entry.ConfigId, info);
            banked.Add(new BankedPackage(entry, info.Name, info.Icon, info.Size)
            {
                Traits = TraitsOf(config, entry.ConfigId, entry.Dye, entry.Skin, entry.IsPurchased, entry.Paid, shop),
            });
        }

        var menuOn = MenuOpenOn();

        return new BankRead.Ready(new Bank(home, banked, contents.Bonus, build.GetFreePackagePointCount(), _shop.Rows(), menuOn, PieceOf(config, agents, scope, menuOn)) { Facts = facts });
    }

    /// <summary>
    /// The placed furniture the click menu is open on, when it is one the game lets the player both move and take down
    /// at home (so a spot can take its package again); null for a yard package, a fixture of the home such as the
    /// basement entrance, a shop's counter, or a shut menu. A broken read costs only the
    /// Pack up entry.
    /// </summary>
    private PlacedPiece? PieceOf(ConfigManager config, AgentManager agents, (IntPtr, bool, bool) scope, long? menuOn)
    {
        if (menuOn is not { } id) return null;

        try
        {
            return ReadPiece(config, agents, scope, id);
        }
        catch (Exception ex)
        {
            ReportOnce("read the placed furniture", ex);

            return null;
        }
    }

    private PlacedPiece? ReadPiece(ConfigManager config, AgentManager agents, (IntPtr, bool, bool) scope, long id)
    {
        var furniture = PlacedFurniture(agents, id);

        if (furniture == null) return null;

        var configId = furniture.AgentConfigId;
        var row = Row(config, configId);

        if (row == null || !PackRules.IsPackable(FactsOf(config, furniture, row))) return null;

        var info = Info(config, scope, configId);
        var isStory = StoryFurniture(config).Contains(configId) || furniture._IsGuidanceFurniture_k__BackingField || furniture.IsSoleMainEventAnchor(configId);

        return new PlacedPiece(id, configId, info.Name, info.Size, furniture._DyeSlot_k__BackingField, HoldsItems(furniture, row), BlockOf(furniture), isStory, IsInLayout(), RefundPaid(row), LossOf(furniture), ManureOf(furniture), furniture.SkinId);
    }

    /// <summary>
    /// What the game's Layout screen goes by: it shows Move when MoveFunc is set, and Remove when RemoveFunc is set and
    /// the piece is not one that comes down only in an endless save. MapConfigId is the map the piece stands on.
    /// </summary>
    private static PieceFacts FactsOf(ConfigManager config, Furniture furniture, Config_Furniture row) => new(
        HasMove: row.MoveFunc is { Count: > 0 },
        HasRemove: row.RemoveFunc is { Count: > 0 },
        IsRemoveHiddenHere: furniture.IsDemolishHiddenOutsideEndless(),
        MapType: MapTypeOf(config, furniture.MapConfigId),
        SlotType: row.SlotType);

    private static int? MapTypeOf(ConfigManager config, int mapId) => mapId > 0 ? config.Get_Config_MapPoint(mapId)?.Type : null;

    /// <summary>The game's Layout screen (plan mode) is open: there a click on a yard package does nothing unless an install is under way.</summary>
    private static bool IsInLayout() => GameSingleton.Existing<BattleLogicWorld>()?._IsPlanMode_k__BackingField ?? false;

    /// <summary>A placed piece still standing, not a package and not one being carried or put down.</summary>
    private static Furniture? PlacedFurniture(AgentManager agents, long id)
    {
        var furniture = agents.GetAgent(id)?.TryCast<Furniture>();

        return furniture != null && furniture._IsShow_k__BackingField ? furniture : null;
    }

    private static bool HoldsItems(Furniture furniture, Config_Furniture row)
    {
        if (row._BagId_k__BackingField <= 0) return false;

        var items = GameSingleton.Existing<BattleLogicWorld>()?._ItemManager?.GetItemDataList(furniture.InstanceId);

        return items != null && items.Count > 0;
    }

    /// <summary>
    /// The game's reason it will not take the piece down, the one its Layout screen greys the remove button with: a
    /// plant on it (unless the pot is idle or the plant poor), or anything AE_DisableFurniture refuses (in use, switched
    /// on, busy, a robot out, something on top).
    /// </summary>
    private static string? BlockOf(Furniture furniture)
    {
        var plant = AgentTools.GetAgentComponent<PlantComponent>(furniture);

        if (plant != null && plant._State_k__BackingField is not PlantState.Idle and not PlantState.Poor) return GameKey.Text_FF_PlantingCantRemove;

        return AE_DisableFurniture.TryGetDemolishBlockTip(furniture, out var tip) ? GameNames.NonEmpty(tip) ?? "" : null;
    }

    /// <summary>What taking the piece down would throw away, or null when nothing.</summary>
    private static PieceLoss? LossOf(Furniture furniture) => PieceLosses.Of(KeptStateOf(furniture));

    /// <summary>
    /// A coop, cage or fish pond keeps its animals and upgrades on its HusbandryComponent, which the game drops when the
    /// piece comes down. The doghouse part reads what PetManager.OnDogHouseRemoved checks before it costs the dog.
    /// </summary>
    private static KeptState KeptStateOf(Furniture furniture)
    {
        var husbandry = AgentTools.GetAgentComponent<HusbandryComponent>(furniture);
        var pets = GameSingleton.Existing<BattleLogicWorld>()?._PetManager;
        var pet = pets?.Save;

        return new KeptState(
            Live: husbandry == null ? 0 : (husbandry.GetAnimals()?.Count ?? 0) + (husbandry.GetEggs()?.Count ?? 0) + (husbandry.GetPending()?.Count ?? 0),
            HasUpgrades: husbandry != null && HasUpgrades(husbandry),
            IsCountedDogHouse: furniture.IsCountedDogHouse(),
            DogHouses: pets?.GetInstalledDogHouseCount() ?? 0,
            HasDog: pet != null && pet.Species == DogSpecies,
            IsPenaltyOff: pets == null || pets.IsLocked || PetManager.IsPreDisasterChapter());
    }

    private static bool HasUpgrades(HusbandryComponent husbandry)
    {
        var tiers = new List<int>();
        var handedIn = new List<int>();

        if (husbandry.UpgradeTiers != null)
        {
            foreach (var tier in husbandry.UpgradeTiers.Values) tiers.Add(tier);
        }

        if (husbandry.UpgradeGot != null)
        {
            foreach (var materials in husbandry.UpgradeGot.Values)
            {
                if (materials == null) continue;

                foreach (var count in materials.Values) handedIn.Add(count);
            }
        }

        return PieceLosses.HasUpgrades(tiers, husbandry.UpgradeBuilding, handedIn, husbandry.Lamps);
    }

    /// <summary>For the Uninstall prep log.</summary>
    private static string LossReason(PieceLoss loss) => loss switch
    {
        PieceLoss.Animals => "it has animals or eggs in it",
        PieceLoss.Upgrades => "its upgrades would be lost",
        _ => "it is the dog's only doghouse",
    };

    /// <summary>Only the yard's numbered spots: the car's spot and the boxes by the doors are left alone.</summary>
    private List<HomePackage> ReadHome(ConfigManager config, AgentManager agents, BuildComponent build, (IntPtr, bool, bool) scope, IReadOnlyDictionary<long, int> looks, ShopTerms shop, Dictionary<int, PackageFacts> facts)
    {
        var home = new List<HomePackage>();
        var points = build._PackagePointMap_k__BackingField;

        if (points == null) return home;

        var sources = build.PurchaseSourceMap;

        foreach (var spot in Spots(agents, points))
        {
            var id = spot.Id;
            var bag = spot.Bag;
            var info = Info(config, scope, spot.ConfigId);
            var isPurchased = sources != null && sources.ContainsKey(id);
            var paid = isPurchased ? build.GetPurchasePaid(id) : BuildComponent.PAID_UNKNOWN;
            var skin = looks.GetValueOrDefault(id);

            NoteFacts(facts, spot.ConfigId, info);

            // IsSelected and IsAltSelected are only the hover highlight (name shown, outline), which every package the
            // click menu is open on has; a package being carried or placed is hidden instead.
            home.Add(new HomePackage(
                id,
                spot.ConfigId,
                info.Name,
                info.Icon,
                info.Size,
                !bag._IsShow_k__BackingField,
                isPurchased,
                paid,
                isPurchased ? sources![id] : 0,
                bag._DyeSlot_k__BackingField,
                skin)
            {
                Traits = TraitsOf(config, spot.ConfigId, bag._DyeSlot_k__BackingField, skin, isPurchased, paid, shop),
            });
        }

        return home;
    }

    /// <summary>
    /// The power is worked out at every read, as talents change it. The game's sum takes the package's own upgrades by an
    /// id, and a package has none yet, so it gets 0.
    /// </summary>
    private void NoteFacts(Dictionary<int, PackageFacts> facts, int configId, FurnitureInfo info)
    {
        if (facts.ContainsKey(configId)) return;

        var row = Row(_describing!, configId);
        var power = row is { PowerCost: > 0 } ? PowerManager.GetEffectivePowerCost(row, 0) : 0f;

        facts[configId] = new PackageFacts(info.Description, info.Spot, power, info.Cells);
    }

    private PackageTraits TraitsOf(ConfigManager config, int configId, int dyeSlot, int skin, bool isPurchased, int paid, ShopTerms shop)
    {
        if (dyeSlot == 0 && skin == 0 && !isPurchased) return PackageTraits.Plain;

        return new PackageTraits(ColorOf(dyeSlot), LookOf(config, skin), isPurchased ? RefundOf(Row(config, configId), paid, shop) : null);
    }

    private static PackageColor? ColorOf(int dyeSlot)
    {
        var dye = DyePaletteRules.GetDyeItemBySlot(dyeSlot);

        if (dye <= 0 || GameNames.NonEmpty(GameKey.GetDyeColorName(dye)) is not { } name) return null;

        return new PackageColor(name, GameNames.NonEmpty(DyePaletteRules.GetDyeHex(dye)) ?? "#888888");
    }

    /// <summary>A look is named after the DLC it came with, whose id is the look's id.</summary>
    private static string? LookOf(ConfigManager config, int skin)
    {
        var table = skin == 0 ? null : config._Config_Dlc_Dict;

        if (table == null || !table.TryGetValue(skin, out var row) || row == null) return null;

        return GameNames.Translate(config, row.Name) ?? GameNames.NonEmpty(row.Name_Local);
    }

    /// <summary>
    /// What the shop gives back, worked out as BagFurniture.ReturnToShop does. It refuses pets, and furniture that came
    /// with a gift the player no longer has in full, so those get none.
    /// </summary>
    private int? RefundOf(Config_Furniture? row, int paid, ShopTerms shop)
    {
        if (row == null || GameKey.IsPetAdoptFurniture(row)) return null;
        if (row.PurchaseRewardSetId > 0 && !HasGift(row.PurchaseRewardSetId, shop.BuyerId)) return null;

        return paid >= 0 ? paid : FurniturePriceRule.CalcPrice(row.FurniturePrice, 0f, shop.Discount);
    }

    /// <summary>Whether the player still has all of a purchase's gift. The gift is watched from then on, as using it up moves no package.</summary>
    private bool HasGift(int rewardSetId, long buyerId)
    {
        _giftsWatched.Add(rewardSetId);

        return BagFurniture.HasFullPurchaseGiftInBag(rewardSetId, buyerId);
    }

    /// <summary>
    /// The yard's packages, in id order, looked up again only when the spot map changes (a package placed, moved off,
    /// banked or taken out, or a new save). A spot whose package the game has not made yet is looked for again next time.
    /// </summary>
    private List<HomeSpot> Spots(AgentManager agents, Il2CppSystem.Collections.Generic.Dictionary<long, string> points)
    {
        var stamp = (agents.Pointer, points.Pointer, points._version, points.Count);

        if (_hasSpots && stamp == _spotsStamp) return _spots;

        var isComplete = true;

        _spots.Clear();

        foreach (var spot in points)
        {
            if (!PackageSizes.IsHomePackageSpot(spot.Value)) continue;

            var bag = agents.GetAgent(spot.Key)?.TryCast<BagFurniture>();

            if (bag == null)
            {
                isComplete = false;

                continue;
            }

            if (bag._IsDoorBox_k__BackingField) continue;

            _spots.Add(new HomeSpot(spot.Key, bag, bag._FurnitureConfigId_k__BackingField));
        }

        _spots.Sort(ById);
        _spotsStamp = stamp;
        _hasSpots = isComplete;
        LogHomeCount(_spots.Count);

        return _spots;
    }

    /// <summary>
    /// The bank's entries, read again only when the save's counters changed. The counters hold much more than the bank,
    /// so a re-read that finds the same entries keeps the generation, and the view is not rebuilt for it.
    /// </summary>
    private BankContents Contents(Il2CppSystem.Collections.Generic.Dictionary<string, int> counters)
    {
        var stamp = (counters.Pointer, counters._version, counters.Count);

        if (_contents != null && stamp == _contentsStamp) return _contents;

        var contents = BankCounters.Read(Copy(counters));

        if (_contents == null || !contents.SameAs(_contents)) _contentsGeneration++;

        _contents = contents;
        _contentsStamp = stamp;

        return contents;
    }

    /// <summary>A furniture's name, icon and shelf, looked up once per loaded tables, language and icon index.</summary>
    private FurnitureInfo Info(ConfigManager config, (IntPtr, bool, bool) scope, int configId)
    {
        _describing = config;

        return _furniture.Get(scope, configId);
    }

    private FurnitureInfo Describe(int configId)
    {
        var config = _describing!;
        var row = Row(config, configId);
        var size = row == null ? null : PackageSizes.Of(row.SlotType, StoryFurniture(config).Contains(configId));

        return new FurnitureInfo(NameOf(config, configId), Icons()?.Resolve(row?.ICON), size)
        {
            Description = GameNames.Translate(config, row?.Des) ?? GameNames.NonEmpty(row?.Des_Local) ?? "",
            Spot = row == null ? "" : GameNames.NonEmpty(GameKey.GetSlotTypeName(row.SlotType)) ?? "",
            Cells = CellsOf(config, row?.BagId ?? 0),
        };
    }

    /// <summary>How many slots a storage piece holds, from its bag's width and height, or 0 when it stores nothing.</summary>
    private static int CellsOf(ConfigManager config, int bagId)
    {
        var table = bagId <= 0 ? null : config._Config_Bag_Dict;

        if (table == null || !table.TryGetValue(bagId, out var bag) || bag?.Size is not { Count: 2 } size) return 0;

        return size[0] * size[1];
    }

    /// <summary>Read once per loaded tables: the item table does not change while the game runs.</summary>
    private IReadOnlySet<int> StoryFurniture(ConfigManager config)
    {
        if (_storyFurniture != null && config.Pointer == _storyConfig) return _storyFurniture;

        var items = new List<(int, int)>();
        var all = config.Get_Config_Item_All();

        if (all != null)
        {
            foreach (var item in all)
            {
                if (item.Value != null) items.Add((item.Value.TargetFurnitureID, item.Value.price));
            }
        }

        _storyFurniture = StoryPackages.From(items);
        _storyConfig = config.Pointer;
        _log($"{_storyFurniture.Count} story furniture found");

        return _storyFurniture;
    }

    /// <summary>
    /// The furniture table read directly: the game's getter logs an error for every id it lacks, and a log write is slow.
    /// </summary>
    private static Config_Furniture? Row(ConfigManager config, int configId)
    {
        var table = config._Config_Furniture_Dict;

        return table != null && table.TryGetValue(configId, out var row) ? row : null;
    }

    private static int RefundPaid(Config_Furniture? row) => row == null ? PackRun.PaidUnknown : PackageModels.RefundPaid(row.FurniturePrice, row.PawnPrice);

    private static string NameOf(ConfigManager config, int configId)
    {
        var row = Row(config, configId);

        return GameNames.Translate(config, row?.Name) ?? GameNames.NonEmpty(row?.Name_Local) ?? GameNames.NonEmpty(row?.Name) ?? $"Package {configId}";
    }

    private static int? SlotTypeOf(int configId)
    {
        var config = GameSingleton.Existing<ConfigManager>();

        return config == null ? null : Row(config, configId)?.SlotType;
    }

    private static void WriteEntry(Il2CppSystem.Collections.Generic.Dictionary<string, int> counters, BankEntry entry)
    {
        foreach (var (key, value) in BankCounters.Write(entry)) counters[key] = value;
    }

    private static void ClearEntry(Il2CppSystem.Collections.Generic.Dictionary<string, int> counters, int slot)
    {
        foreach (var key in BankCounters.Keys(slot)) counters.Remove(key);
    }

    private static List<KeyValuePair<string, int>> Copy(Il2CppSystem.Collections.Generic.Dictionary<string, int> counters)
    {
        var copy = new List<KeyValuePair<string, int>>();

        foreach (var counter in counters)
        {
            if (counter.Key != null && counter.Key.StartsWith(BankCounters.Prefix, StringComparison.Ordinal)) copy.Add(new KeyValuePair<string, int>(counter.Key, counter.Value));
        }

        return copy;
    }

    /// <summary>The save's counters: null on the title screen and while a save loads.</summary>
    private static Il2CppSystem.Collections.Generic.Dictionary<string, int>? Counters() => GameCounter.Cur?.GameCounterDict;

    private static BuildComponent? Build()
    {
        var role = LoadedGame()?.Role;

        return role == null ? null : AgentTools.GetAgentComponent<BuildComponent>(role);
    }

    /// <summary>
    /// Null on the title screen and while a save loads. The countdown before the disaster counts: that is when each loop
    /// opens with shopping, so the bank must work there too.
    /// </summary>
    private static (BattleLogicWorld World, ConfigManager Config, AgentManager Agents, LeadingRole Role)? LoadedGame()
    {
        var world = GameSingleton.Existing<BattleLogicWorld>();
        var config = GameSingleton.Existing<ConfigManager>();
        var agents = world?._AgentManager;
        var role = agents?.GetLeadingRole();

        if (world == null || config == null || agents == null || role == null) return null;

        return (world, config, agents, role);
    }

    /// <summary>
    /// Logs why the bank is shut, once each time the reason changes, so a hidden HUD button can be explained. The line is
    /// built only then, not every refresh.
    /// </summary>
    private BankState NotReady(BankPlace place, string reason, bool isChinese, int mode = 0)
    {
        if (!ReferenceEquals(reason, _loggedNotReady) || mode != _loggedNotReadyMode)
        {
            _log(mode == 0 ? "bank shut: " + reason : $"bank shut: {reason} {(GameMode)mode}");
            _loggedNotReady = reason;
            _loggedNotReadyMode = mode;
        }

        return new BankState(place, IsShopOpen: false, Menu: null, isChinese);
    }

    private static UnityEngine.Vector3 PositionOf(BaseAgent agent) => AgentTools.GetAgentComponent<TransformComponent>(agent)?.Position ?? UnityEngine.Vector3.zero;

    /// <summary>
    /// The web icons once the Toolkit's worker has walked the folder; null until then, and the panel shows letters. The
    /// scan never fails: a folder it cannot read gives the empty index, and its note says why.
    /// </summary>
    private IconIndex? Icons()
    {
        if (_icons != null) return _icons;
        if (!_iconScan.IsCompleted) return null;

        _log(_iconScan.Result.Note);
        _icons = _iconScan.Result.Icons;

        return _icons;
    }

    private void LogHomeCount(int count)
    {
        if (count == _loggedHomeCount) return;

        _loggedHomeCount = count;
        _log($"{count} packages in the yard");
    }

    /// <summary>A broken click menu costs only the menu's Bank entry, never the rest of the bank.</summary>
    private long? MenuOpenOn()
    {
        try
        {
            return GameMenu.OpenOn();
        }
        catch (Exception ex)
        {
            ReportOnce("read the click menu", ex);

            return null;
        }
    }

    private void ReportOnce(string operation, Exception ex)
    {
        if (_reportedFailures.Add(operation)) _log($"{operation} failed (each kind reported once): {ex}");
    }

    private readonly record struct HomeSpot(long Id, BagFurniture Bag, int ConfigId);

    /// <summary>A package with a kept look, as it was just before an install: where it would go, as what, and the look.</summary>
    private readonly record struct Installing(long BagId, int ConfigId, string Node, int Skin);

    private sealed record FurnitureInfo(string Name, string? Icon, PackageSize? Size)
    {
        public string Description { get; init; } = "";
        public string Spot { get; init; } = "";
        public int Cells { get; init; }
    }

    /// <summary>What a refund is worked out with: the shop's discount and who bought the furniture.</summary>
    private readonly record struct ShopTerms(float Discount, long BuyerId);
}
