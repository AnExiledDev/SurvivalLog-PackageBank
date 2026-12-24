using ExiledToolkit.Kit;
using PackageBank.Core;
using Xunit;

namespace PackageBank.Tests;

public class TranslationTests
{
    [Fact]
    public void Every_line_is_translated_in_every_language_the_mod_comes_in()
    {
        var problems = TranslationCheck.Problems(typeof(TranslationTests).Assembly, "PackageBank", typeof(Texts));

        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }
}
