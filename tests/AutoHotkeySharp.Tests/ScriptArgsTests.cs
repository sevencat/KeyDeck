using AHK;
using Xunit;

namespace AutoHotkeySharp.Tests;

public sealed class ScriptArgsTests
{
    [Fact]
    public void AArgs_DefaultsToEmptyArray()
    {
        Assert.Equal(0L, ScriptTest.RunInt("return A_Args.Length"));
        Assert.Equal(string.Empty, ScriptTest.RunString("return A_Args[1]"));
    }

    [Fact]
    public void AArgs_ExposesScriptOptionsArgsAsOneBasedArray()
    {
        var options = new ScriptOptions { Args = ["测试", "hello world"] };

        Assert.Equal("2|测试|hello world", ScriptTest.RunString(
            "return A_Args.Length . \"|\" . A_Args[1] . \"|\" . A_Args[2]",
            options));
        Assert.Equal(2L, ScriptTest.RunInt("return A_Args.Count", options));
    }

    [Fact]
    public void GoogleSearchStyleScript_JoinsArgsAndEncodesQuery()
    {
        string script = """
            Keyword := ""
            if (A_Args.Length > 0) {
                for Arg in A_Args {
                    if (Keyword = "")
                        Keyword := Arg
                    else
                        Keyword .= " " . Arg
                }
            } else {
                Keyword := "fallback"
            }
            Keyword := Trim(Keyword)
            EncodedQuery := UriEncode(Keyword)
            return "https://www.google.com/search?q=" . EncodedQuery

            UriEncode(Uri) {
                Var := Buffer(StrPut(Uri, "UTF-8") - 1)
                StrPut(Uri, Var, "UTF-8")
                Res := ""
                Loop Var.Size {
                    Code := NumGet(Var, A_Index - 1, "UChar")
                    if ((Code >= 0x30 && Code <= 0x39)
                        || (Code >= 0x41 && Code <= 0x5A)
                        || (Code >= 0x61 && Code <= 0x7A)
                        || Code = 0x2D || Code = 0x2E || Code = 0x5F || Code = 0x7E)
                        Res .= Chr(Code)
                    else
                        Res .= Format("%{:02X}", Code)
                }
                return Res
            }
            """;

        Assert.Equal(
            "https://www.google.com/search?q=%E4%BD%A0%E5%A5%BD%20world",
            ScriptTest.RunString(script, new ScriptOptions { Args = ["你好", "world"] }));
        Assert.Equal(
            "https://www.google.com/search?q=fallback",
            ScriptTest.RunString(script));
    }
}
