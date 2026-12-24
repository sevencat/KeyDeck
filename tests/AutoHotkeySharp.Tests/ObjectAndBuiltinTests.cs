using AHK;
using AHK.Values;
using Xunit;

namespace AutoHotkeySharp.Tests;

public sealed class ObjectAndBuiltinTests
{
    [Fact]
    public void ArrayLiteralIndexingAndMethods()
    {
        string script = """
            arr := [1, 2, 3]
            arr.Push(4)
            last := arr.Pop()
            arr.InsertAt(2, 9)
            arr.RemoveAt(3)
            len := arr.Length
            has := arr.Has(2)
            clone := arr.Clone()
            clone[1] := 99
            return len . "," . has . "," . arr[1] . "," . arr[2] . "," . last . "," . clone[1] . "," . arr[-1]
            """;

        Assert.Equal("3,1,1,9,4,99,3", ScriptTest.RunString(script));
    }

    [Fact]
    public void ArrayLiteralReturnsAhkArrayValue()
    {
        object? value = ScriptTest.Run("return [1, 2]");
        AhkArray array = Assert.IsType<AhkArray>(value);
        Assert.Equal(2, array.Length);
        Assert.Equal(2L, array.Get(2));
    }

    [Fact]
    public void MapOperationsAndCaseSense()
    {
        string script = """
            m := Map("a", 1, "b", 2)
            m["c"] := 3
            m.Delete("b")
            has := m.Has("a")
            missing := m["zzz"]
            m.CaseSense := "Off"
            m["A"] := 10
            count := m.Count
            return has . "," . missing . "|" . m["a"] . "," . m["c"] . "," . m.CaseSense . "," . count
            """;

        Assert.Equal("1,|10,3,Off,2", ScriptTest.RunString(script));
    }

    [Fact]
    public void ObjectLiteralMemberAndIndexAccess()
    {
        string script = """
            obj := {name: "KeyDeck", 数量: 2}
            obj.enabled := 1
            obj["version"] := "0.1"
            has := obj.HasProp("NAME")
            obj.DeleteProp("enabled")
            return obj.name . "|" . obj.数量 . "|" . obj.version . "|" . has . "|" . obj.HasProp("enabled")
            """;

        Assert.Equal("KeyDeck|2|0.1|1|0", ScriptTest.RunString(script));
    }

    [Fact]
    public void ReadingMissingPropertyThrows()
    {
        AhkException exception = Assert.Throws<AhkException>(() => ScriptTest.Run("obj := {a: 1}\nreturn obj.missing"));
        Assert.Equal(2, exception.Line);
        Assert.Contains("missing", exception.Message);
    }

    [Fact]
    public void CoreBuiltinFunctionsWork()
    {
        string script = """
            result := StrLen("KeyDeck")
            sub := SubStr("abcdef", 2, 3)
            upper := StrUpper("ab")
            lower := StrLower("AB")
            pos := InStr("abcabc", "bc")
            replaced := StrReplace("a-b-c", "-", "+")
            trimmed := Trim("  hi  ")
            integer := Integer("42")
            flt := Float("1.5")
            num := Number("0x10")
            str := String(123)
            isNum := IsNumber("3.5")
            isObj := IsObject([1])
            ty := Type("x")
            absVal := Abs(-3)
            rounded := Round(2.5)
            floored := Floor(2.9)
            ceiled := Ceil(2.1)
            minimum := Min(5, 2, 8)
            maximum := Max(5, 2, 8)
            modv := Mod(7, 3)
            sqrtv := Sqrt(9)
            chr := Chr(65)
            ord := Ord("A")
            return result . "," . sub . "," . upper . "," . lower . "," . pos . "," . replaced . "," . trimmed . "," . integer . "," . flt . "," . num . "," . str . "," . isNum . "," . isObj . "," . ty . "," . absVal . "," . rounded . "," . floored . "," . ceiled . "," . minimum . "," . maximum . "," . modv . "," . sqrtv . "," . chr . "," . ord
            """;

        Assert.Equal(
            "7,bcd,AB,ab,2,a+b+c,hi,42,1.5,16,123,1,1,String,3,3,2,3,2,8,1,3,A,65",
            ScriptTest.RunString(script));
    }

    [Fact]
    public void ArrayMapObjectConstructorsWork()
    {
        string script = """
            arr := Array(1, 2)
            m := Map("k", 5)
            o := Object("name", "x")
            return arr.Length . "," . m["k"] . "," . o.name . "," . Type(arr) . "," . Type(m) . "," . Type(o)
            """;

        Assert.Equal("2,5,x,Array,Map,Object", ScriptTest.RunString(script));
    }

    [Fact]
    public void CustomBuiltinFunctionsCanBeRegistered()
    {
        var engine = new ScriptEngine();
        engine.Builtins.Register("Triple", (_, args) => AhkValueOps.ToInteger(args[0]) * 3, 1, 1);
        engine.Builtins.Register("CurrentScript", (context, _) => context.Options.ScriptName, 0, 0);

        var options = new ScriptOptions { ScriptName = "demo.ahk" };
        Assert.Equal(21, Convert.ToInt64(engine.Run("return Triple(7)", options).ReturnValue));
        Assert.Equal("demo.ahk", engine.Run("return CurrentScript()", options).ReturnValue);
        Assert.Equal(9, Convert.ToInt64(engine.Run("f := Func(\"Triple\")\nreturn f(3)", options).ReturnValue));
    }

    [Fact]
    public void BuiltinArgumentCountIsChecked()
    {
        var engine = new ScriptEngine();
        engine.Builtins.Register("Triple", (_, args) => AhkValueOps.ToInteger(args[0]) * 3, 1, 1);

        AhkException exception = Assert.Throws<AhkException>(() => engine.Run("return Triple(1, 2)"));
        Assert.Equal(1, exception.Line);
        Assert.Contains("Triple", exception.Message);
        Assert.Contains("exactly 1", exception.Message);
    }

    [Fact]
    public void InvalidRegistryArgumentsThrow()
    {
        var registry = new BuiltinFunctionRegistry();
        Assert.Throws<ArgumentException>(() => registry.Register(" ", (_, _) => null));
        Assert.Throws<ArgumentNullException>(() => registry.Register("X", null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => registry.Register("X", (_, _) => null, -1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => registry.Register("X", (_, _) => null, 2, 1));
    }
}
