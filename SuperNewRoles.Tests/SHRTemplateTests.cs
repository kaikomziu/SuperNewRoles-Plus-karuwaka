using System.Linq;
using SuperNewRoles.Mode;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRTemplateTests
{
    [Theory]
    [InlineData("/t rule")]
    [InlineData("/T rule")]
    [InlineData("/template rule")]
    public void TemplateAliasesAcceptTag(string command)
    {
        Assert.Equal("Template", SHRChatCommands.Parse(command, out var argument).ToString());
        Assert.Equal("rule", argument);
    }

    [Fact]
    public void TemplatesPreserveDuplicateOrderColonsAndJapaneseText()
    {
        var entries = SHRTemplates.Parse(new[] { "test:案内\\n次の行:https://example.com", "invalid", "test:二通目", "empty:", ":invalid" });
        Assert.Equal(new[] { "test", "test" }, entries.Select(entry => entry.Tag));
        Assert.Equal("案内\n次の行:https://example.com", entries[0].Text);
        Assert.Equal("二通目", entries[1].Text);
    }

    [Fact]
    public void ReplacementsPreserveDollarSignsAndUnknownTokensWithoutRecursion()
        => Assert.Equal("$1\\name {{Other}} {{unknown}}", SHRTemplates.Expand("{{PlayerName}} {{unknown}}",
            key => key == "PlayerName" ? "$1\\name {{Other}}" : null));
}
