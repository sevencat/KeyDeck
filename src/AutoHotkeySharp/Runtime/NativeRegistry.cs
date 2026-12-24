using System.Runtime.InteropServices;

namespace AHK.Runtime;

/// <summary>Registry Win32 imports (advapi32) shared by <see cref="P1RegistryBuiltins"/>.</summary>
internal static unsafe partial class NativeMethods
{
    internal const uint KEY_READ = 0x20019;
    internal const uint KEY_SET_VALUE = 0x0002;
    internal const uint KEY_WRITE = 0x20006;
    internal const uint KEY_WOW64_64KEY = 0x0100;

    internal const uint REG_SZ = 1;
    internal const uint REG_EXPAND_SZ = 2;
    internal const uint REG_BINARY = 3;
    internal const uint REG_DWORD = 4;
    internal const uint REG_MULTI_SZ = 7;
    internal const uint REG_QWORD = 11;

    internal static readonly IntPtr HKEY_CLASSES_ROOT = new(unchecked((int)0x80000000));
    internal static readonly IntPtr HKEY_CURRENT_USER = new(unchecked((int)0x80000001));
    internal static readonly IntPtr HKEY_LOCAL_MACHINE = new(unchecked((int)0x80000002));
    internal static readonly IntPtr HKEY_USERS = new(unchecked((int)0x80000003));
    internal static readonly IntPtr HKEY_CURRENT_CONFIG = new(unchecked((int)0x80000005));

    [LibraryImport("advapi32.dll", EntryPoint = "RegOpenKeyExW", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int RegOpenKeyExW(IntPtr hKey, string? lpSubKey, uint ulOptions, uint samDesired, out IntPtr phkResult);

    [LibraryImport("advapi32.dll", EntryPoint = "RegCreateKeyExW", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int RegCreateKeyExW(
        IntPtr hKey,
        string lpSubKey,
        uint reserved,
        string? lpClass,
        uint dwOptions,
        uint samDesired,
        IntPtr lpSecurityAttributes,
        out IntPtr phkResult,
        out uint lpdwDisposition);

    [LibraryImport("advapi32.dll", EntryPoint = "RegQueryValueExW", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int RegQueryValueExW(
        IntPtr hKey,
        string lpValueName,
        IntPtr lpReserved,
        out uint lpType,
        byte* lpData,
        ref uint lpcbData);

    [LibraryImport("advapi32.dll", EntryPoint = "RegSetValueExW", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int RegSetValueExW(
        IntPtr hKey,
        string lpValueName,
        uint reserved,
        uint dwType,
        byte* lpData,
        uint cbData);

    [LibraryImport("advapi32.dll", EntryPoint = "RegDeleteValueW", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int RegDeleteValueW(IntPtr hKey, string lpValueName);

    [LibraryImport("advapi32.dll", EntryPoint = "RegDeleteKeyW", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int RegDeleteKeyW(IntPtr hKey, string lpSubKey);

    [LibraryImport("advapi32.dll", EntryPoint = "RegDeleteTreeW", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int RegDeleteTreeW(IntPtr hKey, string lpSubKey);

    [LibraryImport("advapi32.dll", EntryPoint = "RegCloseKey")]
    internal static partial int RegCloseKey(IntPtr hKey);
}
