using AHK;
using Xunit;

namespace AutoHotkeySharp.Tests;

public sealed class FunctionTests
{
    [Fact]
    public void FunctionsAreHoistedAndCallableBeforeDefinition()
    {
        string script = """
            result := Add(2, 3)
            return result
            Add(a, b) {
                return a + b
            }
            """;

        Assert.Equal(5, ScriptTest.RunInt(script));
    }

    [Fact]
    public void RecursiveFunctionWorks()
    {
        string script = """
            Factorial(n) {
                if (n <= 1)
                    return 1
                return n * Factorial(n - 1)
            }
            return Factorial(5)
            """;

        Assert.Equal(120, ScriptTest.RunInt(script));
    }

    [Fact]
    public void ArrowFunctionDefinitionWorks()
    {
        string script = """
            Square(x) => x * x
            return Square(6)
            """;

        Assert.Equal(36, ScriptTest.RunInt(script));
    }

    [Fact]
    public void DefaultParametersAndVariadicArgumentsAndSpread()
    {
        string script = """
            Greet(name, greeting := "你好") {
                return greeting . "，" . name
            }
            Sum(args*) {
                total := 0
                for v in args
                    total += v
                return total
            }
            nums := [4, 5]
            return Greet("KeyDeck") . "|" . Sum(1, 2, 3) . "|" . Sum(nums*)
            """;

        Assert.Equal("你好，KeyDeck|6|9", ScriptTest.RunString(script));
    }

    [Fact]
    public void FunctionReferencesLambdasAndCallMethod()
    {
        string script = """
            Add(a, b) {
                return a + b
            }
            Multiply(a, b) {
                return a * b
            }
            Apply(fn, a, b) {
                return fn(a, b)
            }
            f := Func("Add")
            g := Multiply
            double := x => x * 2
            ignore := (*) => 42
            return f.Call(2, 3) . "|" . g(4, 5) . "|" . Apply((x, y) => x - y, 10, 4) . "|" . double(5) . "|" . ignore(1, 2, 3)
            """;

        Assert.Equal("5|20|6|10|42", ScriptTest.RunString(script));
    }

    [Fact]
    public void LambdaCapturesOuterLocalVariables()
    {
        string script = """
            MakeCounter(start) {
                n := start
                return () => ++n
            }
            counter := MakeCounter(10)
            return counter() . "," . counter()
            """;

        Assert.Equal("11,12", ScriptTest.RunString(script));
    }

    [Fact]
    public void GlobalDeclarationAllowsFunctionToModifyGlobal()
    {
        string script = """
            total := 0
            Add(d) {
                global total
                total += d
            }
            Add(3)
            Add(4)
            return total
            """;

        Assert.Equal(7, ScriptTest.RunInt(script));
    }

    [Fact]
    public void FunctionVariablesAreLocalByDefault()
    {
        string script = """
            x := 1
            SetLocal() {
                x := 2
                return x
            }
            return SetLocal() . "," . x
            """;

        Assert.Equal("2,1", ScriptTest.RunString(script));
    }

    [Fact]
    public void ReadingGlobalWithoutGlobalDeclarationFails()
    {
        string script = "x := 1\nRead() {\n    return x\n}\nreturn Read()";
        AhkException exception = Assert.Throws<AhkException>(() => ScriptTest.Run(script));
        Assert.Equal(3, exception.Line);
        Assert.Contains("x", exception.Message);
    }

    [Fact]
    public void TooFewArgumentsReportsCallLine()
    {
        string script = """
            Add(a, b) {
                return a + b
            }
            return Add(1)
            """;

        AhkException exception = Assert.Throws<AhkException>(() => ScriptTest.Run(script));
        Assert.Equal(4, exception.Line);
        Assert.Contains("Too few arguments", exception.Message);
    }

    [Fact]
    public void TooManyArgumentsReportsCallLine()
    {
        string script = "Add(a) {\n    return a\n}\nreturn Add(1, 2)";
        AhkException exception = Assert.Throws<AhkException>(() => ScriptTest.Run(script));
        Assert.Equal(4, exception.Line);
        Assert.Contains("Too many arguments", exception.Message);
    }

    [Fact]
    public void CallingNonFunctionVariableFails()
    {
        AhkException exception = Assert.Throws<AhkException>(() => ScriptTest.Run("x := 5\nx()"));
        Assert.Equal(2, exception.Line);
        Assert.Contains("not callable", exception.Message);
    }

    [Fact]
    public void CallingMissingFunctionFails()
    {
        AhkException exception = Assert.Throws<AhkException>(() => ScriptTest.Run("Missing(1)"));
        Assert.Equal(1, exception.Line);
        Assert.Contains("nonexistent function", exception.Message);
    }
}
