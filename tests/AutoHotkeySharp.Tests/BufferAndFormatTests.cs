using AHK;
using Xunit;

namespace AutoHotkeySharp.Tests;

public sealed class BufferAndFormatTests
{
    [Fact]
    public void Format_SupportsPrintfStyleSpecifiersAndEscapes()
    {
        Assert.Equal("E4", ScriptTest.RunString("return Format(\"{:02X}\", 228)"));
        Assert.Equal("%E4", ScriptTest.RunString("return Format(\"%{:02X}\", 228)"));
        Assert.Equal("a-00FF-{x}", ScriptTest.RunString("return Format(\"{1}-{2:04X}-{{x}}\", \"a\", 255)"));
        Assert.Equal("   ab|cd   |", ScriptTest.RunString("return Format(\"{:5}|{:-5}|\", \"ab\", \"cd\")"));
        Assert.Equal("1.50|+7|0x00ff", ScriptTest.RunString("return Format(\"{:.2f}|{:+d}|{:#06x}\", 1.5, 7, 255)"));
        Assert.Equal("10", ScriptTest.RunString("return Format(\"{:o}\", 8)"));
        Assert.Equal("0|", ScriptTest.RunString("return Format(\"{:d}\", 0) . \"|\""));
        Assert.Throws<AhkException>(() => ScriptTest.Run("return Format(\"{:Q}\", 1)"));
        Assert.Throws<AhkException>(() => ScriptTest.Run("return Format(\"{2}\", 1)"));
    }

    [Fact]
    public void StrPut_ReturnsBytesIncludingTerminatorAndWritesBuffer()
    {
        Assert.Equal(4, ScriptTest.RunInt("return StrPut(\"你\", \"UTF-8\")"));
        Assert.Equal(4, ScriptTest.RunInt("return StrPut(\"abc\", \"UTF-8\")"));
        Assert.Equal(8, ScriptTest.RunInt("return StrPut(\"abc\")"));
        Assert.Equal("4|c|0", ScriptTest.RunString("""
            buf := Buffer(4)
            written := StrPut("abc", buf, "UTF-8")
            return written . "|" . Chr(buf[2]) . "|" . NumGet(buf, 3, "UChar")
            """));
    }

    [Fact]
    public void Buffer_SizeFillIndexingAndResizeWork()
    {
        Assert.Equal("4|65|65", ScriptTest.RunString("""
            buf := Buffer(4, 0x41)
            return buf.Size . "|" . buf[0] . "|" . buf[3]
            """));
        Assert.Equal("1|5", ScriptTest.RunString("""
            buf := Buffer(3)
            buf[1] := 257
            buf.Size := 5
            return buf[1] . "|" . buf.Size
            """));
        Assert.Equal(1L, ScriptTest.Run("return IsObject(Buffer(2))"));
        Assert.Throws<AhkException>(() => ScriptTest.Run("return Buffer(-1)"));
        Assert.Throws<AhkException>(() => ScriptTest.Run("buf := Buffer(2)\nreturn buf[2]"));
    }

    [Fact]
    public void NumGet_ReadsTypedValuesAndChecksBounds()
    {
        Assert.Equal(4660L, ScriptTest.Run("""
            buf := Buffer(4)
            buf[0] := 0x34
            buf[1] := 0x12
            return NumGet(buf, 0, "UShort")
            """));
        Assert.Equal(-2L, ScriptTest.Run("""
            buf := Buffer(2)
            buf[0] := 0xFE
            buf[1] := 0xFF
            return NumGet(buf, 0, "Short")
            """));
        Assert.Equal(1.5, ScriptTest.RunDouble("""
            buf := Buffer(4)
            buf[0] := 0x00
            buf[1] := 0x00
            buf[2] := 0xC0
            buf[3] := 0x3F
            return NumGet(buf, 0, "Float")
            """));
        Assert.Throws<AhkException>(() => ScriptTest.Run("buf := Buffer(2)\nreturn NumGet(buf, 1, \"UInt\")"));
        Assert.Throws<AhkException>(() => ScriptTest.Run("return NumGet(123, 0, \"UChar\")"));
        Assert.Throws<AhkException>(() => ScriptTest.Run("return NumGet(Buffer(4), 0, \"Bogus\")"));
    }

    [Fact]
    public void Loop_SetsAIndexForOuterAndInnerLoops()
    {
        Assert.Equal("12:1;12:2;12:3;|0", ScriptTest.RunString("""
            out := ""
            Loop 3 {
                Loop 2 {
                    out .= A_Index
                }
                out .= ":" . A_Index . ";"
            }
            return out . "|" . A_Index
            """));
        Assert.Equal(10L, ScriptTest.RunInt("""
            total := 0
            Loop {
                total += A_Index
                if (A_Index >= 4)
                    break
            }
            return total
            """));
    }

    [Fact]
    public void UriEncode_BuiltinEncodesUtf8WithRfc3986UnreservedSet()
    {
        Assert.Equal("%E4%BD%A0%20a-b_c.d~%21", ScriptTest.RunString("return UriEncode(\"你 a-b_c.d~!\")"));
        Assert.Equal(string.Empty, ScriptTest.RunString("return UriEncode(\"\")"));
        Assert.Equal(
            "https%3A%2F%2Fexample.com%2F%3Fq%3D1%26b%3D2",
            ScriptTest.RunString("return UriEncode(\"https://example.com/?q=1&b=2\")"));
        Assert.Equal(
            "%E6%B5%8B%E8%AF%95",
            ScriptTest.RunString("return UriEncode(A_Args[1])", new ScriptOptions { Args = ["测试"] }));
    }

    [Fact]
    public void UriEncodeScript_EncodesUtf8BytesLikeAutoHotkeyV2()
    {
        string script = """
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
            return UriEncode("你 a-b_c.d~!")
            """;

        Assert.Equal("%E4%BD%A0%20a-b_c.d~%21", ScriptTest.RunString(script));
        Assert.Equal("https://google.com%E4%BD%A0%20a-b_c.d~%21",
            ScriptTest.RunString("""
                EncodedQuery := "%E4%BD%A0%20a-b_c.d~%21"
                return "https://google.com" . EncodedQuery
                """));
    }
}
