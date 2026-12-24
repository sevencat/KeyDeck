using AHK;
using Xunit;

namespace AutoHotkeySharp.Tests;

public sealed class LanguageCoreTests
{
    [Fact]
    public void ChineseIdentifiersAndCommentsAreSupported()
    {
        string script = """
            ; 行注释
            #Requires AutoHotkey v2.0
            名称 := "钥匙"
            /* 块注释
               可以跨行 */
            数量 := 2
            合计 := 数量 + 3 ; 尾随注释
            return 名称 . "：" . 合计
            """;

        Assert.Equal("钥匙：5", ScriptTest.RunString(script));
    }

    [Fact]
    public void StringEscapesUseBacktick()
    {
        string script = "return \"行1`n行2`t!\"";
        Assert.Equal("行1\n行2\t!", ScriptTest.RunString(script));
    }

    [Fact]
    public void UnterminatedBlockCommentFailsValidation()
    {
        ScriptValidationResult result = new ScriptEngine().Validate("x := 1\n/* 未结束");
        Assert.False(result.IsValid);
        Assert.Equal(2, result.Diagnostics[0].Line);
        Assert.Contains("block comment", result.Diagnostics[0].Message);
    }

    [Theory]
    [InlineData("return 2 + 3 * 4", 14)]
    [InlineData("return (2 + 3) * 4", 20)]
    [InlineData("return 10 // 3", 3)]
    [InlineData("return -2 ** 2", -4)]
    [InlineData("return 2 ** 3 ** 2", 512)]
    [InlineData("return 0x10 + 2", 18)]
    [InlineData("return 7 - 2 - 1", 4)]
    [InlineData("return 15 / 4", 3.75)]
    [InlineData("return 6 & 3", 2)]
    [InlineData("return 6 | 1", 7)]
    [InlineData("return 6 ^ 3", 5)]
    [InlineData("return ~0", -1)]
    [InlineData("return 1 << 4", 16)]
    [InlineData("return 16 >> 2", 4)]
    public void ArithmeticAndBitwiseOperators(string script, double expected)
    {
        Assert.Equal(expected, ScriptTest.RunDouble(script), precision: 10);
    }

    [Fact]
    public void ConcatenationPrecedenceAndImplicitExpressions()
    {
        Assert.Equal("a3", ScriptTest.RunString("return \"a\" . 1 + 2"));
        Assert.Equal("ab", ScriptTest.RunString("return \"a\" . \"b\""));
        Assert.Equal("1+2", ScriptTest.RunString("return 1 . \"+\" . 2"));
    }

    [Theory]
    [InlineData("return \"abc\" = \"ABC\"", 1)]
    [InlineData("return \"abc\" == \"ABC\"", 0)]
    [InlineData("return 5 = \"5\"", 1)]
    [InlineData("return 5 != 6", 1)]
    [InlineData("return 5 <> 5", 0)]
    [InlineData("return 10 > 2", 1)]
    [InlineData("return 2 >= 2", 1)]
    [InlineData("return \"b\" > \"a\"", 1)]
    [InlineData("return 1 and 0", 0)]
    [InlineData("return 1 or 0", 1)]
    [InlineData("return not 0", 1)]
    public void ComparisonAndLogicalOperators(string script, long expected)
    {
        Assert.Equal(expected, ScriptTest.RunInt(script));
    }

    [Fact]
    public void LogicalOperatorsShortCircuit()
    {
        Assert.Equal(0, ScriptTest.RunInt("x := 0\nreturn x && missing"));
        Assert.Equal(1, ScriptTest.RunInt("x := 1\nreturn x || missing"));
    }

    [Fact]
    public void AssignmentOperatorsAndIncrementDecrement()
    {
        string script = """
            x := 10
            x += 5
            x -= 2
            x *= 2
            x //= 2
            y := x++
            x++
            ++x
            a := b := 7
            arr := [1, 2]
            arr[2] := 9
            obj := {value: 1}
            obj.value += 4
            obj["value"] *= 2
            return x . "," . y . "," . a . "," . b . "," . arr[2] . "," . obj.value
            """;

        Assert.Equal("16,13,7,7,9,10", ScriptTest.RunString(script));
    }

    [Fact]
    public void TernaryExpressionIsRightAssociative()
    {
        Assert.Equal("yes", ScriptTest.RunString("return 1 ? \"yes\" : \"no\""));
        Assert.Equal(3, ScriptTest.RunInt("return 0 ? 1 : 1 ? 3 : 4"));
    }

    [Fact]
    public void StringsAndNumbersCoerceInMath()
    {
        Assert.Equal(7, ScriptTest.RunInt("return \"5\" + 2"));
        Assert.Equal(5, ScriptTest.RunInt("return \"5\" * 1"));
        Assert.Equal(0, ScriptTest.RunInt("return \"\" + 0"));
        Assert.Throws<AhkException>(() => ScriptTest.Run("return \"abc\" + 1"));
    }

    [Fact]
    public void WhileLoopIfElseBreakContinueAndSingleLineBodies()
    {
        string script = """
            i := 0
            total := 0
            while (i < 5) {
                i++
                if (i = 3)
                    continue
                total += i
            }
            if (total = 12)
                total += 1
            else
                total := 0
            return total
            """;

        Assert.Equal(13, ScriptTest.RunInt(script));
    }

    [Fact]
    public void LoopCountAndInfiniteLoopWithBreak()
    {
        string script = """
            total := 0
            loop 3 {
                total += 10
            }
            n := 0
            loop {
                n++
                if (n >= 3)
                    break
            }
            return total + n
            """;

        Assert.Equal(33, ScriptTest.RunInt(script));
    }

    [Fact]
    public void ForLoopsEnumerateArraysMapsAndObjects()
    {
        string script = """
            total := 0
            arr := [1, 2, 3]
            for v in arr {
                total += v
            }
            for idx, val in arr {
                if (idx = 2)
                    break
                total += val
            }
            m := Map("a", 1, "b", 2)
            keys := ""
            for k, v in m {
                keys .= k
                total += v
            }
            obj := {x: 10, y: 20}
            for name, value in obj {
                keys .= name
                total += value
            }
            return total . "|" . keys
            """;

        Assert.Equal("40|abxy", ScriptTest.RunString(script));
    }

    [Fact]
    public void BreakAndContinueOutsideLoopsThrow()
    {
        AhkException breakException = Assert.Throws<AhkException>(() => ScriptTest.Run("break"));
        Assert.Contains("break", breakException.Message);

        AhkException continueException = Assert.Throws<AhkException>(() => ScriptTest.Run("continue"));
        Assert.Contains("continue", continueException.Message);
    }

    [Fact]
    public void UninitializedVariableReadReportsLineNumber()
    {
        string script = "x := 1\ny := x + missing\nreturn y";
        AhkException exception = Assert.Throws<AhkException>(() => ScriptTest.Run(script));
        Assert.Equal(2, exception.Line);
        Assert.Contains("missing", exception.Message);
        Assert.Contains("has not been assigned", exception.Message);
    }

    [Fact]
    public void AssignmentToUninitializedCompoundVariableFails()
    {
        AhkException exception = Assert.Throws<AhkException>(() => ScriptTest.Run("x := 1\ntotal += x"));
        Assert.Equal(2, exception.Line);
        Assert.Contains("total", exception.Message);
    }

    [Fact]
    public void DivideByZeroReportsLineNumber()
    {
        AhkException exception = Assert.Throws<AhkException>(() => ScriptTest.Run("x := 1\ny := x / 0"));
        Assert.Equal(2, exception.Line);
        Assert.Contains("Division by zero", exception.Message);
    }

    [Fact]
    public void ThrowRaisesAhkExceptionWithMessageAndLine()
    {
        string script = "if (1) {\n    throw \"出错了\"\n}\nreturn 1";
        AhkException exception = Assert.Throws<AhkException>(() => ScriptTest.Run(script));
        Assert.Equal("出错了", exception.Message);
        Assert.Equal(2, exception.Line);
    }

    [Fact]
    public void ParenthesesAndBlocksAllowMultilineStatements()
    {
        string script = """
            x := (
                1 +
                2
            )
            if (x = 3) {
                return "ok"
            }
            return "no"
            """;

        Assert.Equal("ok", ScriptTest.RunString(script));
    }
}
