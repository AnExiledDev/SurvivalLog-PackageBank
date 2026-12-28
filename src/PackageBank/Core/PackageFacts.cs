using System.Collections.Generic;

namespace PackageBank.Core;

/// <summary>
/// What the panel says about a kind of furniture: what it does, the kind of build spot it goes on, the power it uses
/// every ten minutes (0 for none) and how many storage slots it has (0 for none).
/// </summary>
public sealed record PackageFacts(string Description, string Spot, float Power, int Cells)
{
    public static readonly IReadOnlyDictionary<int, PackageFacts> None = new Dictionary<int, PackageFacts>();
}

/// <summary>A color the furniture is dyed in: its name in the game's language and its shade ("#a1b2c3").</summary>
public sealed record PackageColor(string Name, string Hex);

/// <summary>What sets one package apart from others of the same furniture. Refund is null when the shop gives nothing back for it.</summary>
public sealed record PackageTraits(PackageColor? Color, string? Look, int? Refund)
{
    public static readonly PackageTraits Plain = new(null, null, null);
}
