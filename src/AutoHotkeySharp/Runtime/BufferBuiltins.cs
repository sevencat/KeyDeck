using System.Buffers.Binary;
using System.Text;
using AHK.Values;

namespace AHK.Runtime;

/// <summary>
/// Buffer / StrPut / NumGet builtins used by scripts that encode strings or read binary buffers.
/// </summary>
internal static class BufferBuiltins
{
    public static void Register(BuiltinFunctionRegistry registry)
    {
        registry.Register("Buffer", (_, args) =>
        {
            long size = args.Length >= 1 && args[0] is not null ? AhkValueOps.ToInteger(args[0]) : 0;
            if (size < 0 || size > int.MaxValue)
                throw new AhkException($"Invalid buffer size: {size}.");
            byte fill = args.Length >= 2 && args[1] is not null
                ? unchecked((byte)AhkValueOps.ToInteger(args[1]))
                : (byte)0;
            return new AhkBuffer((int)size, fill);
        }, 0, 2);

        registry.Register("StrPut", (_, args) => StrPut(args), 1, 3);
        registry.Register("NumGet", (_, args) => NumGet(args), 1, 3);
    }

    static long StrPut(object?[] args)
    {
        string text = AhkValueOps.ToStringValue(args[0]);
        AhkBuffer? target = null;
        string? encoding = null;

        if (args.Length >= 2 && args[1] is not null)
        {
            if (args[1] is AhkBuffer buffer)
                target = buffer;
            else if (args[1] is string encodingName)
                encoding = encodingName;
            else
                throw new AhkException("StrPut targets must be Buffer objects; raw pointers are not supported.");
        }

        if (args.Length >= 3 && args[2] is not null)
        {
            if (args[2] is not string encodingName)
                throw new AhkException("StrPut encoding must be a string such as \"UTF-8\" or \"UTF-16\".");
            encoding = encodingName;
        }

        bool utf8 = IsUtf8(encoding);
        byte[] bytes = utf8 ? Encoding.UTF8.GetBytes(text) : Encoding.Unicode.GetBytes(text);
        int terminatorSize = utf8 ? 1 : 2;

        if (target is null)
            return bytes.Length + terminatorSize;

        byte[] destination = target.Data;
        int copyLength = Math.Min(bytes.Length, destination.Length);
        Array.Copy(bytes, destination, copyLength);

        long written = copyLength;
        if (copyLength == bytes.Length && destination.Length >= bytes.Length + terminatorSize)
        {
            Array.Clear(destination, bytes.Length, terminatorSize);
            written = bytes.Length + terminatorSize;
        }
        return written;
    }

    static bool IsUtf8(string? encoding)
    {
        if (string.IsNullOrWhiteSpace(encoding))
            return false;
        return encoding.Trim().ToLowerInvariant() switch
        {
            "utf-8" or "utf8" => true,
            "utf-16" or "utf16" or "unicode" or "cp1200" => false,
            "cp0" or "ansi" or "default" => Encoding.Default.CodePage == Encoding.UTF8.CodePage,
            _ => throw new AhkException($"Unsupported StrPut encoding \"{encoding}\" (supported: UTF-8, UTF-16/Unicode, CP0)."),
        };
    }

    static object NumGet(object?[] args)
    {
        if (args[0] is not AhkBuffer buffer)
            throw new AhkException("NumGet source must be a Buffer object; raw pointers are not supported.");

        long offset = args.Length >= 2 && args[1] is not null ? AhkValueOps.ToInteger(args[1]) : 0;
        string type = args.Length >= 3 && args[2] is not null ? AhkValueOps.ToStringValue(args[2]).Trim() : "UPtr";
        if (offset < 0)
            throw new AhkException($"NumGet offset cannot be negative: {offset}.");

        ReadOnlySpan<byte> data = buffer.Data.AsSpan();
        switch (type.ToLowerInvariant())
        {
            case "uchar":
                return (long)ReadBytes(data, offset, 1)[0];
            case "char":
                return (long)(sbyte)ReadBytes(data, offset, 1)[0];
            case "ushort":
                return (long)BinaryPrimitives.ReadUInt16LittleEndian(ReadBytes(data, offset, 2));
            case "short":
                return (long)BinaryPrimitives.ReadInt16LittleEndian(ReadBytes(data, offset, 2));
            case "uint":
                return (long)BinaryPrimitives.ReadUInt32LittleEndian(ReadBytes(data, offset, 4));
            case "int":
                return (long)BinaryPrimitives.ReadInt32LittleEndian(ReadBytes(data, offset, 4));
            case "int64":
                return BinaryPrimitives.ReadInt64LittleEndian(ReadBytes(data, offset, 8));
            case "uint64":
                return unchecked((long)BinaryPrimitives.ReadUInt64LittleEndian(ReadBytes(data, offset, 8)));
            case "ptr":
                return IntPtr.Size == 8
                    ? BinaryPrimitives.ReadInt64LittleEndian(ReadBytes(data, offset, 8))
                    : (long)BinaryPrimitives.ReadInt32LittleEndian(ReadBytes(data, offset, 4));
            case "uptr":
                return IntPtr.Size == 8
                    ? unchecked((long)BinaryPrimitives.ReadUInt64LittleEndian(ReadBytes(data, offset, 8)))
                    : (long)BinaryPrimitives.ReadUInt32LittleEndian(ReadBytes(data, offset, 4));
            case "float":
                return (double)BitConverter.Int32BitsToSingle(
                    BinaryPrimitives.ReadInt32LittleEndian(ReadBytes(data, offset, 4)));
            case "double":
                return BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(ReadBytes(data, offset, 8)));
            default:
                throw new AhkException($"Unsupported NumGet type \"{type}\".");
        }
    }

    static ReadOnlySpan<byte> ReadBytes(ReadOnlySpan<byte> data, long offset, int size)
    {
        if (offset > int.MaxValue - size || offset + size > data.Length)
            throw new AhkException(
                $"NumGet read of {size} byte(s) at offset {offset} exceeds buffer Size ({data.Length}).");
        return data.Slice((int)offset, size);
    }
}
