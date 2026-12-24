using AHK.Values;

namespace AHK.Runtime;

internal static class ScriptGuiBuiltins
{
    public static void Register(BuiltinFunctionRegistry registry)
    {
        registry.Register("Gui", (context, args) =>
        {
            string? options = OptionalString(args, 0);
            string? title = OptionalString(args, 1);
            return context.Interpreter.Gui.CreateWindow(options, title);
        }, 0, 3);

        registry.Register("Menu", (context, _) => context.Interpreter.Gui.CreateMenu(), 0, 0);

        registry.Register("MenuBar", (context, _) => context.Interpreter.Gui.CreateMenu(isMenuBar: true), 0, 0);
    }

    static string? OptionalString(object?[] args, int index)
    {
        if (index >= args.Length || args[index] is null)
            return null;
        return AhkValueOps.ToStringValue(args[index]);
    }
}
