using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using AHK.Values;

namespace AHK.Runtime;

/// <summary>
/// P1 registry builtins backed by advapi32. Supports HKCR/HKCU/HKLM/HKU/HKCC and the common
/// value types REG_SZ, REG_EXPAND_SZ, REG_DWORD, REG_QWORD, REG_BINARY and REG_MULTI_SZ.
/// </summary>
internal static unsafe class P1RegistryBuiltins
{
    public static void Register(BuiltinFunctionRegistry registry)
    {
        registry.Register("RegRead", (context, args) => HandleRead(context, args), 1, 3);

        registry.Register("RegWrite", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            object? value = args.Length >= 1 ? args[0] : null;
            string typeText = AutomationBuiltins.GetOptionalStringArg(args, 1) ?? "REG_SZ";
            string keyName = AhkValueOps.ToStringValue(args[2]);
            string valueName = AutomationBuiltins.GetOptionalStringArg(args, 3) ?? string.Empty;

            uint type = ParseValueType(typeText);
            (IntPtr root, string subKey) = ParseKeyPath(keyName);
            byte[] data = EncodeValue(value, type, typeText);

            IntPtr hKey = OpenForWrite(root, subKey);
            try
            {
                fixed (byte* pointer = data)
                {
                    int status = NativeMethods.RegSetValueExW(
                        hKey,
                        valueName,
                        0,
                        type,
                        data.Length == 0 ? null : pointer,
                        (uint)data.Length);
                    if (status != 0)
                    {
                        state.LastError = status;
                        throw new AhkException($"Failed to write registry value \"{keyName}\" (error {status}).");
                    }
                }
            }
            finally
            {
                NativeMethods.RegCloseKey(hKey);
            }
            return string.Empty;
        }, 3, 4);

        registry.Register("RegDelete", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            string keyName = AhkValueOps.ToStringValue(args[0]);
            string valueName = AutomationBuiltins.GetOptionalStringArg(args, 1) ?? string.Empty;
            (IntPtr root, string subKey) = ParseKeyPath(keyName);

            int status = OpenKey(root, subKey, NativeMethods.KEY_SET_VALUE, out IntPtr hKey);
            if (status != 0)
            {
                state.LastError = status;
                throw new AhkException($"Failed to open registry key \"{keyName}\" (error {status}).");
            }

            try
            {
                status = NativeMethods.RegDeleteValueW(hKey, valueName);
                if (status != 0)
                {
                    state.LastError = status;
                    throw new AhkException($"Failed to delete registry value \"{keyName}\" (error {status}).");
                }
            }
            finally
            {
                NativeMethods.RegCloseKey(hKey);
            }
            return string.Empty;
        }, 1, 2);

        registry.Register("RegDeleteKey", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            string keyName = AhkValueOps.ToStringValue(args[0]);
            (IntPtr root, string subKey) = ParseKeyPath(keyName);
            if (subKey.Length == 0)
                throw new AhkException("Cannot delete a registry root key.");

            int status = NativeMethods.RegDeleteTreeW(root, subKey);
            if (status != 0)
            {
                state.LastError = status;
                throw new AhkException($"Failed to delete registry key \"{keyName}\" (error {status}).");
            }

            // RegDeleteTree removes the key and its values/subkeys; delete the key itself if it remains.
            int openStatus = NativeMethods.RegOpenKeyExW(root, subKey, 0, NativeMethods.KEY_READ, out IntPtr hKey);
            if (openStatus == 0)
            {
                NativeMethods.RegCloseKey(hKey);
                status = NativeMethods.RegDeleteKeyW(root, subKey);
                if (status != 0)
                {
                    state.LastError = status;
                    throw new AhkException($"Failed to delete registry key \"{keyName}\" (error {status}).");
                }
            }
            return string.Empty;
        }, 1, 1);

        registry.Register("RegCreateKey", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            string keyName = AhkValueOps.ToStringValue(args[0]);
            (IntPtr root, string subKey) = ParseKeyPath(keyName);
            if (subKey.Length == 0)
                return string.Empty;

            int status = NativeMethods.RegCreateKeyExW(
                root,
                subKey,
                0,
                null,
                0,
                NativeMethods.KEY_WRITE | NativeMethods.KEY_WOW64_64KEY,
                IntPtr.Zero,
                out IntPtr hKey,
                out _);
            if (status != 0)
            {
                state.LastError = status;
                throw new AhkException($"Failed to create registry key \"{keyName}\" (error {status}).");
            }
            NativeMethods.RegCloseKey(hKey);
            return string.Empty;
        }, 1, 1);
    }

    static object HandleRead(ScriptRuntimeContext context, object?[] args)
    {
        AutomationState state = context.Interpreter.Automation;
        string keyName = AhkValueOps.ToStringValue(args[0]);
        string valueName = AutomationBuiltins.GetOptionalStringArg(args, 1) ?? string.Empty;
        bool hasDefault = args.Length >= 3;

        (IntPtr root, string subKey) = ParseKeyPath(keyName);
        int status = OpenKey(root, subKey, NativeMethods.KEY_READ, out IntPtr hKey);
        if (status != 0)
        {
            if (hasDefault)
                return args[2] ?? string.Empty;
            state.LastError = status;
            throw new AhkException($"Failed to open registry key \"{keyName}\" (error {status}).");
        }

        try
        {
            uint type = 0;
            uint size = 0;
            status = NativeMethods.RegQueryValueExW(hKey, valueName, IntPtr.Zero, out type, null, ref size);
            if (status != 0)
            {
                if (hasDefault)
                    return args[2] ?? string.Empty;
                state.LastError = status;
                throw new AhkException($"Failed to read registry value \"{keyName}\" (error {status}).");
            }

            byte[] data = new byte[Math.Max(size, 1u)];
            uint actualSize = size;
            fixed (byte* pointer = data)
            {
                status = NativeMethods.RegQueryValueExW(hKey, valueName, IntPtr.Zero, out type, pointer, ref actualSize);
            }
            if (status != 0)
            {
                if (hasDefault)
                    return args[2] ?? string.Empty;
                state.LastError = status;
                throw new AhkException($"Failed to read registry value \"{keyName}\" (error {status}).");
            }

            int length = (int)Math.Min(actualSize, (uint)data.Length);
            switch (type)
            {
                case NativeMethods.REG_SZ:
                    return DecodeString(data, length);
                case NativeMethods.REG_EXPAND_SZ:
                    return Environment.ExpandEnvironmentVariables(DecodeString(data, length));
                case NativeMethods.REG_DWORD:
                    return length >= 4 ? (long)BitConverter.ToUInt32(data, 0) : 0L;
                case NativeMethods.REG_QWORD:
                    return length >= 8 ? BitConverter.ToInt64(data, 0) : 0L;
                case NativeMethods.REG_MULTI_SZ:
                {
                    string joined = length == 0 ? string.Empty : Encoding.Unicode.GetString(data, 0, length);
                    var array = new AhkArray();
                    foreach (string item in joined.Split('\0'))
                    {
                        if (item.Length == 0)
                            break;
                        array.Push(item);
                    }
                    return array;
                }
                default:
                    return length == 0 ? string.Empty : Convert.ToHexString(data, 0, length);
            }
        }
        finally
        {
            NativeMethods.RegCloseKey(hKey);
        }
    }

    static string DecodeString(byte[] data, int length)
    {
        string text = Encoding.Unicode.GetString(data, 0, length);
        int terminator = text.IndexOf('\0');
        return terminator >= 0 ? text[..terminator] : text;
    }

    static byte[] EncodeValue(object? value, uint type, string typeText)
    {
        switch (type)
        {
            case NativeMethods.REG_SZ:
            case NativeMethods.REG_EXPAND_SZ:
            {
                string text = value is null ? string.Empty : AhkValueOps.ToStringValue(value);
                return Encoding.Unicode.GetBytes(text + "\0");
            }
            case NativeMethods.REG_DWORD:
            {
                uint number = unchecked((uint)ToInteger(value));
                return BitConverter.GetBytes(number);
            }
            case NativeMethods.REG_QWORD:
            {
                long number = ToInteger(value);
                return BitConverter.GetBytes(number);
            }
            case NativeMethods.REG_BINARY:
                return ParseBinaryValue(value);
            case NativeMethods.REG_MULTI_SZ:
            {
                if (value is AhkArray array)
                {
                    var builder = new StringBuilder();
                    foreach (object? item in array.Items)
                    {
                        builder.Append(AhkValueOps.ToDisplayString(item));
                        builder.Append('\0');
                    }
                    builder.Append('\0');
                    return Encoding.Unicode.GetBytes(builder.ToString());
                }
                string single = value is null ? string.Empty : AhkValueOps.ToStringValue(value);
                return Encoding.Unicode.GetBytes(single + "\0\0");
            }
            default:
                throw new AhkException($"Unsupported registry value type \"{typeText}\".");
        }
    }

    static long ToInteger(object? value)
    {
        if (value is null)
            return 0;
        if (value is long integer)
            return integer;
        if (value is double floating)
            return (long)Math.Truncate(floating);
        return AhkValueOps.ToInteger(value);
    }

    static byte[] ParseBinaryValue(object? value)
    {
        if (value is AhkArray array)
        {
            var bytes = new byte[array.Length];
            for (int i = 0; i < bytes.Length; i++)
                bytes[i] = unchecked((byte)ToInteger(array.Items[i]));
            return bytes;
        }

        string text = value is null ? string.Empty : AhkValueOps.ToStringValue(value).Trim();
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            text = text[2..];
        var cleaned = new StringBuilder(text.Length);
        foreach (char ch in text)
        {
            if (char.IsWhiteSpace(ch) || ch is ',' or '-' or ':')
                continue;
            cleaned.Append(ch);
        }
        if (cleaned.Length == 0)
            return [];
        if (cleaned.Length % 2 != 0)
            cleaned.Insert(0, '0');
        try
        {
            return Convert.FromHexString(cleaned.ToString());
        }
        catch (FormatException)
        {
            throw new AhkException($"Invalid hexadecimal data \"{text}\".");
        }
    }

    static uint ParseValueType(string typeText)
    {
        string normalized = (typeText ?? string.Empty).Trim().ToUpperInvariant();
        if (normalized.Length == 0)
            normalized = "REG_SZ";
        if (!normalized.StartsWith("REG_", StringComparison.Ordinal))
            normalized = "REG_" + normalized;
        return normalized switch
        {
            "REG_SZ" => NativeMethods.REG_SZ,
            "REG_EXPAND_SZ" => NativeMethods.REG_EXPAND_SZ,
            "REG_DWORD" => NativeMethods.REG_DWORD,
            "REG_QWORD" => NativeMethods.REG_QWORD,
            "REG_BINARY" => NativeMethods.REG_BINARY,
            "REG_MULTI_SZ" => NativeMethods.REG_MULTI_SZ,
            _ => throw new AhkException($"Unsupported registry value type \"{typeText}\"."),
        };
    }

    static IntPtr OpenForWrite(IntPtr root, string subKey)
    {
        uint access = NativeMethods.KEY_WRITE | NativeMethods.KEY_WOW64_64KEY;
        if (subKey.Length == 0)
        {
            int openStatus = NativeMethods.RegOpenKeyExW(root, null, 0, access, out IntPtr rootKey);
            if (openStatus != 0)
                throw new AhkException($"Failed to open registry root key (error {openStatus}).");
            return rootKey;
        }

        int status = NativeMethods.RegCreateKeyExW(
            root,
            subKey,
            0,
            null,
            0,
            access,
            IntPtr.Zero,
            out IntPtr hKey,
            out _);
        if (status != 0)
            throw new AhkException($"Failed to create or open registry key (error {status}).");
        return hKey;
    }

    static int OpenKey(IntPtr root, string subKey, uint access, out IntPtr hKey)
    {
        return NativeMethods.RegOpenKeyExW(
            root,
            subKey.Length == 0 ? null : subKey,
            0,
            access | NativeMethods.KEY_WOW64_64KEY,
            out hKey);
    }

    static (IntPtr Root, string SubKey) ParseKeyPath(string keyName)
    {
        string path = (keyName ?? string.Empty).Trim();
        if (path.Length == 0)
            throw new AhkException("Registry key name cannot be empty.");

        int separator = path.IndexOf('\\');
        string rootName = separator < 0 ? path : path[..separator];
        string subKey = separator < 0 ? string.Empty : path[(separator + 1)..].Trim('\\');

        string upper = rootName.ToUpperInvariant();
        IntPtr root = upper switch
        {
            "HKCR" or "HKEY_CLASSES_ROOT" => NativeMethods.HKEY_CLASSES_ROOT,
            "HKCU" or "HKEY_CURRENT_USER" => NativeMethods.HKEY_CURRENT_USER,
            "HKLM" or "HKEY_LOCAL_MACHINE" => NativeMethods.HKEY_LOCAL_MACHINE,
            "HKU" or "HKEY_USERS" => NativeMethods.HKEY_USERS,
            "HKCC" or "HKEY_CURRENT_CONFIG" => NativeMethods.HKEY_CURRENT_CONFIG,
            _ => throw new AhkException($"Invalid registry root key \"{rootName}\" in \"{keyName}\"."),
        };
        return (root, subKey);
    }
}
