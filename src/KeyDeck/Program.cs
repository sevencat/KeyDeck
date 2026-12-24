using AwAUI.Desktop;
using AwAUI.Platform;
using KeyDeck;

namespace KeyDeck;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        using var guard = SingleInstanceGuard.TryAcquire(
            "KeyDeck",
            args,
            _ => KeyDeckApp.HandleExternalActivation());

        if (!guard.IsPrimaryInstance)
            return 0;

        return AwAppBuilder.Create().Run<KeyDeckApp>(args);
    }
}
