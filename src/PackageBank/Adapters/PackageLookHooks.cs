using System;
using ExiledToolkit.Game;
using GameCore.HotUpdate.Battle.Logic;

namespace PackageBank.Adapters;

/// <summary>
/// Where a kept look follows its package. AE_InstallBagFurniture.Run turns a yard package into a standing piece, and
/// BuildComponent.LoadGame moves the yard list to the packages' new ids on every load. Both targets were checked in
/// GameAssembly.dll (no relative jump or call in their first 14 bytes). Static because a Harmony patch has nowhere else
/// to look.
/// </summary>
internal static class PackageLookHooks
{
    private static Action _beforeInstall = () => { };
    private static Action _afterInstall = () => { };
    private static Action<BuildComponent, Il2CppSystem.Collections.Generic.Dictionary<long, long>?> _afterLoad = (_, _) => { };

    public static void Apply(PatchKit hooks, Action beforeInstall, Action afterInstall, Action<BuildComponent, Il2CppSystem.Collections.Generic.Dictionary<long, long>?> afterLoad)
    {
        _beforeInstall = beforeInstall;
        _afterInstall = afterInstall;
        _afterLoad = afterLoad;

        hooks.Patch(
            typeof(PackageLookHooks),
            typeof(AE_InstallBagFurniture),
            nameof(AE_InstallBagFurniture.Run),
            prefix: nameof(BeforeInstall),
            postfix: nameof(AfterInstall),
            done: "a packed-up piece gets its appearance back when its package is installed",
            consequence: "a packed-up piece is installed without its appearance, so you put it back on yourself");

        hooks.Patch(
            typeof(PackageLookHooks),
            typeof(BuildComponent),
            nameof(BuildComponent.LoadGame),
            postfix: nameof(AfterLoad),
            done: "a yard package keeps its appearance through a save and load",
            consequence: "a yard package may lose its appearance after a load");
    }

    private static void BeforeInstall() => _beforeInstall();

    private static void AfterInstall() => _afterInstall();

    private static void AfterLoad(BuildComponent __instance, Il2CppSystem.Collections.Generic.Dictionary<long, long>? __1) => _afterLoad(__instance, __1);
}
