using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace KeyDeck.Core.Apps;

/// <summary>
/// AOT-safe parser for the MS-SHLLINK (.lnk) binary format. No COM or reflection is used.
/// </summary>
public static class ShellLinkReader
{
    const int HeaderSize = 0x4C;
    const int MinimumLinkInfoHeaderSize = 0x1C;
    const int ExtendedLinkInfoHeaderSize = 0x24;
    const int IconIndexOffset = 0x38;

    const uint HasLinkTargetIdList = 0x00000001;
    const uint HasLinkInfo = 0x00000002;
    const uint HasName = 0x00000004;
    const uint HasRelativePath = 0x00000008;
    const uint HasWorkingDir = 0x00000010;
    const uint HasArguments = 0x00000020;
    const uint HasIconLocation = 0x00000040;

    const uint VolumeIdAndLocalBasePath = 0x00000001;
    const uint CommonNetworkRelativeLinkAndPathSuffix = 0x00000002;

    const uint EnvironmentVariableDataBlockSignature = 0xA0000001;
    const int EnvironmentVariableDataBlockSize = 0x00000314;
    const int MaxPathChars = 260;

    static ReadOnlySpan<byte> HeaderClsid => [0x01, 0x14, 0x02, 0x00, 0x00, 0x00, 0x00, 0x00, 0xC0, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x46];

    public static ShellLinkInfo Read(string path) => Parse(File.ReadAllBytes(path));

    public static bool TryRead(string path, [NotNullWhen(true)] out ShellLinkInfo? info)
    {
        info = null;
        try
        {
            if (!File.Exists(path)) return false;
            return TryParse(File.ReadAllBytes(path), out info);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return false;
        }
    }

    public static ShellLinkInfo Parse(ReadOnlySpan<byte> data)
    {
        if (!TryParse(data, out ShellLinkInfo? info))
            throw new InvalidDataException("Invalid or truncated shell link data.");
        return info;
    }

    public static bool TryParse(ReadOnlySpan<byte> data, [NotNullWhen(true)] out ShellLinkInfo? info)
    {
        info = null;
        if (data.Length < HeaderSize) return false;
        if (BinaryPrimitives.ReadUInt32LittleEndian(data) != HeaderSize) return false;
        if (!data.Slice(4, 16).SequenceEqual(HeaderClsid)) return false;

        try
        {
            uint linkFlags = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(0x14, 4));
            int iconIndex = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(IconIndexOffset, 4));

            int offset = HeaderSize;

            if ((linkFlags & HasLinkTargetIdList) != 0)
            {
                if (!TryReadUInt16(data, offset, out ushort idListSize)) return false;
                offset += 2;
                if (!CanAdvance(data, offset, idListSize)) return false;
                offset += idListSize;
            }

            string targetPath = string.Empty;
            if ((linkFlags & HasLinkInfo) != 0)
            {
                if (!TryReadLinkInfo(data, offset, out targetPath, out int linkInfoSize)) return false;
                if (!CanAdvance(data, offset, linkInfoSize)) return false;
                offset += linkInfoSize;
            }

            string description = string.Empty;
            string relativePath = string.Empty;
            string workingDirectory = string.Empty;
            string arguments = string.Empty;
            string iconLocation = string.Empty;

            if ((linkFlags & HasName) != 0 && !TryReadCountedUnicodeString(data, ref offset, out description)) return false;
            if ((linkFlags & HasRelativePath) != 0 && !TryReadCountedUnicodeString(data, ref offset, out relativePath)) return false;
            if ((linkFlags & HasWorkingDir) != 0 && !TryReadCountedUnicodeString(data, ref offset, out workingDirectory)) return false;
            if ((linkFlags & HasArguments) != 0 && !TryReadCountedUnicodeString(data, ref offset, out arguments)) return false;
            if ((linkFlags & HasIconLocation) != 0 && !TryReadCountedUnicodeString(data, ref offset, out iconLocation)) return false;

            string? envTarget = TryReadEnvironmentTarget(data, offset);

            if (string.IsNullOrEmpty(targetPath) && !string.IsNullOrEmpty(envTarget))
                targetPath = envTarget;

            info = new ShellLinkInfo
            {
                TargetPath = targetPath,
                Arguments = arguments,
                WorkingDirectory = workingDirectory,
                Description = description,
                RelativePath = relativePath,
                IconLocation = iconLocation,
                IconIndex = iconIndex,
            };
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            info = null;
            return false;
        }
    }

    static bool TryReadLinkInfo(ReadOnlySpan<byte> data, int start, out string targetPath, out int size)
    {
        targetPath = string.Empty;
        size = 0;

        if (!TryReadUInt32(data, start, out uint linkInfoSize) || linkInfoSize < MinimumLinkInfoHeaderSize) return false;
        if (!CanAdvance(data, start, (int)Math.Min(linkInfoSize, int.MaxValue))) return false;
        size = (int)linkInfoSize;

        ReadOnlySpan<byte> linkInfo = data.Slice(start, size);
        uint headerSize = BinaryPrimitives.ReadUInt32LittleEndian(linkInfo.Slice(4, 4));
        if (headerSize < MinimumLinkInfoHeaderSize || headerSize > linkInfoSize) return false;

        uint flags = BinaryPrimitives.ReadUInt32LittleEndian(linkInfo.Slice(8, 4));
        uint volumeIdOffset = BinaryPrimitives.ReadUInt32LittleEndian(linkInfo.Slice(12, 4));
        uint localBasePathOffset = BinaryPrimitives.ReadUInt32LittleEndian(linkInfo.Slice(16, 4));
        uint commonNetworkRelativeLinkOffset = BinaryPrimitives.ReadUInt32LittleEndian(linkInfo.Slice(20, 4));
        uint commonPathSuffixOffset = BinaryPrimitives.ReadUInt32LittleEndian(linkInfo.Slice(24, 4));

        uint localBasePathOffsetUnicode = 0;
        uint commonPathSuffixOffsetUnicode = 0;
        if (headerSize >= ExtendedLinkInfoHeaderSize)
        {
            localBasePathOffsetUnicode = BinaryPrimitives.ReadUInt32LittleEndian(linkInfo.Slice(28, 4));
            commonPathSuffixOffsetUnicode = BinaryPrimitives.ReadUInt32LittleEndian(linkInfo.Slice(32, 4));
        }

        string commonSuffix = string.Empty;
        if (commonPathSuffixOffset != 0 && commonPathSuffixOffset < linkInfo.Length)
            commonSuffix = ReadNullTerminatedAnsi(linkInfo, (int)commonPathSuffixOffset);
        if (commonPathSuffixOffsetUnicode != 0 && commonPathSuffixOffsetUnicode < linkInfo.Length)
        {
            string unicodeSuffix = ReadNullTerminatedUtf16(linkInfo, (int)commonPathSuffixOffsetUnicode);
            if (unicodeSuffix.Length > 0) commonSuffix = unicodeSuffix;
        }

        string localBasePath = string.Empty;
        if ((flags & VolumeIdAndLocalBasePath) != 0)
        {
            if (localBasePathOffsetUnicode != 0 && localBasePathOffsetUnicode < linkInfo.Length)
                localBasePath = ReadNullTerminatedUtf16(linkInfo, (int)localBasePathOffsetUnicode);
            if (localBasePath.Length == 0 && localBasePathOffset != 0 && localBasePathOffset < linkInfo.Length)
                localBasePath = ReadNullTerminatedAnsi(linkInfo, (int)localBasePathOffset);
            _ = volumeIdOffset;
        }

        string networkPath = string.Empty;
        if ((flags & CommonNetworkRelativeLinkAndPathSuffix) != 0 &&
            commonNetworkRelativeLinkOffset != 0 &&
            commonNetworkRelativeLinkOffset < linkInfo.Length)
        {
            networkPath = ReadCommonNetworkRelativeLink(linkInfo, (int)commonNetworkRelativeLinkOffset);
        }

        string basePath = localBasePath.Length > 0 ? localBasePath : networkPath;
        targetPath = CombinePathSuffix(basePath, commonSuffix);
        return true;
    }

    static string ReadCommonNetworkRelativeLink(ReadOnlySpan<byte> linkInfo, int start)
    {
        if (start + 20 > linkInfo.Length) return string.Empty;

        uint size = BinaryPrimitives.ReadUInt32LittleEndian(linkInfo.Slice(start, 4));
        if (size < 20 || start + size > linkInfo.Length) return string.Empty;

        ReadOnlySpan<byte> cnrl = linkInfo.Slice(start, (int)size);
        uint netNameOffset = BinaryPrimitives.ReadUInt32LittleEndian(cnrl.Slice(8, 4));

        if (netNameOffset > 0x14)
        {
            if (cnrl.Length >= 0x18)
            {
                uint netNameOffsetUnicode = BinaryPrimitives.ReadUInt32LittleEndian(cnrl.Slice(0x14, 4));
                if (netNameOffsetUnicode != 0 && netNameOffsetUnicode < cnrl.Length)
                {
                    string unicodeName = ReadNullTerminatedUtf16(cnrl, (int)netNameOffsetUnicode);
                    if (unicodeName.Length > 0) return unicodeName;
                }
            }
        }

        if (netNameOffset != 0 && netNameOffset < cnrl.Length)
            return ReadNullTerminatedAnsi(cnrl, (int)netNameOffset);

        return string.Empty;
    }

    static bool TryReadCountedUnicodeString(ReadOnlySpan<byte> data, ref int offset, out string value)
    {
        value = string.Empty;
        if (!TryReadUInt16(data, offset, out ushort charCount)) return false;
        offset += 2;

        int byteCount = charCount * 2;
        if (!CanAdvance(data, offset, byteCount)) return false;

        ReadOnlySpan<byte> bytes = data.Slice(offset, byteCount);
        value = Encoding.Unicode.GetString(bytes).TrimEnd('\0');
        offset += byteCount;
        return true;
    }

    static string? TryReadEnvironmentTarget(ReadOnlySpan<byte> data, int offset)
    {
        string? target = null;

        while (offset + 8 <= data.Length)
        {
            uint blockSize = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset, 4));
            if (blockSize == 0) break;
            if (blockSize < 8 || offset + blockSize > data.Length) break;

            uint signature = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset + 4, 4));
            if (signature == EnvironmentVariableDataBlockSignature && blockSize >= EnvironmentVariableDataBlockSize)
            {
                ReadOnlySpan<byte> block = data.Slice(offset, (int)blockSize);
                string unicodeTarget = ReadFixedUtf16(block.Slice(8 + MaxPathChars, MaxPathChars * 2));
                string ansiTarget = ReadFixedAnsi(block.Slice(8, MaxPathChars));
                if (unicodeTarget.Length > 0)
                    target = unicodeTarget;
                else if (ansiTarget.Length > 0)
                    target = ansiTarget;
            }

            offset += (int)blockSize;
        }

        return target;
    }

    static string ReadFixedUtf16(ReadOnlySpan<byte> bytes)
    {
        int chars = bytes.Length / 2;
        int length = 0;
        while (length < chars)
        {
            char c = (char)BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(length * 2, 2));
            if (c == '\0') break;
            length++;
        }
        return length == 0 ? string.Empty : Encoding.Unicode.GetString(bytes.Slice(0, length * 2));
    }

    static string ReadFixedAnsi(ReadOnlySpan<byte> bytes)
    {
        int length = bytes.IndexOf((byte)0);
        if (length < 0) length = bytes.Length;
        return length == 0 ? string.Empty : Encoding.Latin1.GetString(bytes.Slice(0, length));
    }

    static string ReadNullTerminatedAnsi(ReadOnlySpan<byte> data, int offset)
    {
        ReadOnlySpan<byte> slice = data.Slice(offset);
        int length = slice.IndexOf((byte)0);
        if (length < 0) length = slice.Length;
        return length == 0 ? string.Empty : Encoding.Latin1.GetString(slice.Slice(0, length));
    }

    static string ReadNullTerminatedUtf16(ReadOnlySpan<byte> data, int offset)
    {
        ReadOnlySpan<byte> slice = data.Slice(offset);
        int length = 0;
        while (length + 2 <= slice.Length)
        {
            if (BinaryPrimitives.ReadUInt16LittleEndian(slice.Slice(length, 2)) == 0) break;
            length += 2;
        }
        return length == 0 ? string.Empty : Encoding.Unicode.GetString(slice.Slice(0, length));
    }

    static string CombinePathSuffix(string basePath, string suffix)
    {
        if (string.IsNullOrEmpty(suffix)) return basePath;
        if (string.IsNullOrEmpty(basePath)) return suffix;
        if (basePath[^1] is '\\' or '/' || suffix[0] is '\\' or '/') return basePath + suffix;
        return basePath + "\\" + suffix;
    }

    static bool CanAdvance(ReadOnlySpan<byte> data, int offset, int count) =>
        offset >= 0 && count >= 0 && offset <= data.Length && count <= data.Length - offset;

    static bool TryReadUInt16(ReadOnlySpan<byte> data, int offset, out ushort value)
    {
        if (!CanAdvance(data, offset, 2))
        {
            value = 0;
            return false;
        }
        value = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(offset, 2));
        return true;
    }

    static bool TryReadUInt32(ReadOnlySpan<byte> data, int offset, out uint value)
    {
        if (!CanAdvance(data, offset, 4))
        {
            value = 0;
            return false;
        }
        value = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset, 4));
        return true;
    }
}
