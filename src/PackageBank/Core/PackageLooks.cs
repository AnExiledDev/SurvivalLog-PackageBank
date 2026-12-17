using System;
using System.Collections.Generic;
using System.Globalization;

namespace PackageBank.Core;

/// <summary>
/// The look (Furniture.SkinId, such as a Christmas one) of each yard package Pack up or Take out made from something that
/// had one. The game keeps a look only on placed furniture, never on a package, so the look waits in the save's counters
/// by package id ("PkgBank_Look_4294967553") and goes back on the piece when the package is installed.
/// </summary>
public static class PackageLooks
{
    public const string Prefix = BankCounters.Prefix + "Look_";

    public static readonly IReadOnlyDictionary<long, int> None = new Dictionary<long, int>();

    public static string Key(long packageId) => Prefix + packageId.ToString(CultureInfo.InvariantCulture);

    /// <summary>The package id of a look counter; false for any other counter.</summary>
    public static bool TryRead(string key, out long packageId)
    {
        packageId = 0;

        return key.StartsWith(Prefix, StringComparison.Ordinal)
            && long.TryParse(key.Substring(Prefix.Length), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out packageId);
    }

    /// <summary>
    /// After a load the game makes every package again under a new id (map: its id in the save to the new one), and
    /// BuildComponent.LoadGame moves its list of yard packages to the new ids the same way, keeping an id the map does not
    /// have (a home package while the player is away). A look follows its package the same way. A look whose package is
    /// not in that list (yard) went with a package the game took away, so it is dropped.
    /// </summary>
    public static IReadOnlyDictionary<long, int> AfterLoad(IReadOnlyDictionary<long, int> looks, IReadOnlyDictionary<long, long> map, IReadOnlySet<long> yard)
    {
        var moved = new Dictionary<long, int>();

        foreach (var (id, look) in looks)
        {
            var newId = map.TryGetValue(id, out var mapped) ? mapped : id;

            if (yard.Contains(newId)) moved[newId] = look;
        }

        return moved;
    }
}
