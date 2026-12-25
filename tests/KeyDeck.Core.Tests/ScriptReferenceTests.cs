using KeyDeck.Core.Scripts;
using Xunit;

namespace KeyDeck.Core.Tests;

public sealed class ScriptReferenceTests
{
    [Fact]
    public void Sections_CoverSyntaxVariablesFunctionsAndArguments()
    {
        Assert.Contains(ScriptReference.Sections, section => section.Title == "语法说明");
        Assert.Contains(ScriptReference.Sections, section => section.Title == "内置变量");
        Assert.Contains(ScriptReference.Sections, section => section.Title == "内置函数");
        Assert.Contains(ScriptReference.Sections, section => section.Title == "常用说明与示例");

        string all = string.Join(
            "\n",
            ScriptReference.Sections.SelectMany(section => section.Entries)
                .Select(entry => entry.Title + " " + entry.Text));

        Assert.Contains("A_Args", all);
        Assert.Contains("A_Index", all);
        Assert.Contains("UriEncode", all);
        Assert.Contains("Format", all);
        Assert.Contains("Buffer", all);
        Assert.Contains("StrPut", all);
        Assert.Contains("NumGet", all);
        Assert.Contains("DataRead", all);
        Assert.Contains("SecretWrite", all);
        Assert.Contains("InputBox", all);
        Assert.Contains("gs 测试", all);
    }
}
