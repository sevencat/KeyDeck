using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using AHK.Values;

namespace AHK.Runtime;

/// <summary>
/// P1 process builtins: existence check, close/kill and wait helpers.
/// </summary>
internal static class P1ProcessBuiltins
{
    public static void Register(BuiltinFunctionRegistry registry)
    {
        registry.Register("ProcessExist", (_, args) =>
        {
            string? target = AutomationBuiltins.GetOptionalStringArg(args, 0);
            return (long)FindProcessId(target);
        }, 0, 1);

        registry.Register("ProcessClose", (context, args) =>
        {
            string? target = AutomationBuiltins.GetOptionalStringArg(args, 0);
            using Process? process = OpenProcess(target);
            if (process is null)
                return 0L;

            int pid = process.Id;
            try
            {
                if (!process.HasExited)
                {
                    process.Kill();
                    process.WaitForExit(3000);
                }
            }
            catch (InvalidOperationException)
            {
            }
            catch (Exception ex) when (ex is Win32Exception or NotSupportedException)
            {
                throw new AhkException($"Failed to close process {pid}: {ex.Message}");
            }
            return (long)pid;
        }, 0, 1);

        registry.Register("ProcessWait", (context, args) =>
        {
            string? target = AutomationBuiltins.GetOptionalStringArg(args, 0);
            double? timeout = TryGetTimeout(args, 1);
            var stopwatch = Stopwatch.StartNew();
            while (true)
            {
                context.CancellationToken.ThrowIfCancellationRequested();
                long pid = FindProcessId(target);
                if (pid > 0)
                    return pid;

                if (IsTimedOut(timeout, stopwatch))
                    return 0L;

                if (context.CancellationToken.WaitHandle.WaitOne(PollDelay(timeout, stopwatch)))
                    context.CancellationToken.ThrowIfCancellationRequested();
            }
        }, 0, 2);

        registry.Register("ProcessWaitClose", (context, args) =>
        {
            string? target = AutomationBuiltins.GetOptionalStringArg(args, 0);
            double? timeout = TryGetTimeout(args, 1);
            using Process? process = OpenProcess(target);
            if (process is null)
                return 0L;

            int pid = process.Id;
            var stopwatch = Stopwatch.StartNew();
            while (true)
            {
                context.CancellationToken.ThrowIfCancellationRequested();
                bool exited;
                try
                {
                    exited = process.HasExited;
                }
                catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or NotSupportedException)
                {
                    exited = true;
                }
                if (exited)
                    return (long)pid;

                if (IsTimedOut(timeout, stopwatch))
                    return 0L;

                if (context.CancellationToken.WaitHandle.WaitOne(PollDelay(timeout, stopwatch)))
                    context.CancellationToken.ThrowIfCancellationRequested();
            }
        }, 0, 2);
    }

    static long FindProcessId(string? target)
    {
        if (string.IsNullOrWhiteSpace(target) || target.Trim() == "0")
            return Environment.ProcessId;

        using Process? process = OpenProcess(target);
        return process is null ? 0L : process.Id;
    }

    static Process? OpenProcess(string? target)
    {
        if (string.IsNullOrWhiteSpace(target) || target.Trim() == "0")
            return TryGetById(Environment.ProcessId);

        string trimmed = target.Trim();
        if (long.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsed))
        {
            if (parsed <= 0 || parsed > int.MaxValue)
                return null;
            return TryGetById((int)parsed);
        }

        string name = trimmed;
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            name = name[..^4];
        if (name.Length == 0)
            return null;

        try
        {
            Process[] processes = Process.GetProcessesByName(name);
            if (processes.Length == 0)
                return null;
            Process first = processes[0];
            for (int i = 1; i < processes.Length; i++)
                processes[i].Dispose();
            return first;
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or NotSupportedException)
        {
            return null;
        }
    }

    static Process? TryGetById(int pid)
    {
        try
        {
            return Process.GetProcessById(pid);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    static double? TryGetTimeout(object?[] args, int index)
    {
        if (index >= args.Length || args[index] is null)
            return null;
        if (args[index] is string text && string.IsNullOrWhiteSpace(text))
            return null;
        double value = AhkValueOps.ToDouble(args[index]);
        return value < 0 ? null : value;
    }

    static bool IsTimedOut(double? timeout, Stopwatch stopwatch) =>
        timeout is double seconds && stopwatch.Elapsed.TotalSeconds >= seconds;

    static int PollDelay(double? timeout, Stopwatch stopwatch)
    {
        if (timeout is not double seconds)
            return 25;
        double remaining = seconds - stopwatch.Elapsed.TotalSeconds;
        return (int)Math.Clamp(remaining * 1000, 1, 25);
    }
}
