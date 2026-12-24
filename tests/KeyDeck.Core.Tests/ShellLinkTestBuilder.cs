using System.Buffers.Binary;
using System.Text;

namespace KeyDeck.Core.Tests;

internal static class ShellLinkTestBuilder
{
    const uint HasLinkTargetIdList = 0x00000001;
    const uint HasLinkInfo = 0x00000002;
    const uint HasName = 0x00000004;
    const uint HasRelativePath = 0x00000008;
    const uint HasWorkingDir = 0x00000010;
    const uint HasArguments = 0x00000020;
    const uint HasIconLocation = 0x00000040;

    static ReadOnlySpan<byte> HeaderClsid =>
        [0x01, 0x14, 0x02, 0x00, 0x00, 0x00, 0x00, 0x00, 0xC0, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x46];

    public static byte[] Build(
        string? localBasePath = null,
        string? commonPathSuffix = null,
        string? localBasePathUnicode = null,
        string? commonPathSuffixUnicode = null,
        string? networkPath = null,
        string? networkPathUnicode = null,
        bool includeIdList = false,
        string? description = null,
        string? relativePath = null,
        string? workingDirectory = null,
        string? arguments = null,
        string? iconLocation = null,
        string? environmentTarget = null,
        int iconIndex = 0)
    {
        uint flags = 0;
        using var body = new MemoryStream();

        if (includeIdList)
        {
            flags |= HasLinkTargetIdList;
            byte[] idList = [0x14, 0x00, 0x1F, 0x50, 0x00, 0x00];
            WriteU16(body, (ushort)idList.Length);
            body.Write(idList);
        }

        bool hasLocal = localBasePath is not null || localBasePathUnicode is not null;
        bool hasNetwork = networkPath is not null || networkPathUnicode is not null;
        if (hasLocal || hasNetwork)
        {
            flags |= HasLinkInfo;
            byte[] linkInfo = BuildLinkInfo(
                localBasePath, commonPathSuffix, localBasePathUnicode, commonPathSuffixUnicode,
                networkPath, networkPathUnicode, hasLocal, hasNetwork);
            body.Write(linkInfo);
        }

        WriteStringData(body, ref flags, HasName, description);
        WriteStringData(body, ref flags, HasRelativePath, relativePath);
        WriteStringData(body, ref flags, HasWorkingDir, workingDirectory);
        WriteStringData(body, ref flags, HasArguments, arguments);
        WriteStringData(body, ref flags, HasIconLocation, iconLocation);

        byte[] header = new byte[0x4C];
        WriteU32(header, 0, 0x4C);
        HeaderClsid.CopyTo(header.AsSpan(4, 16));
        WriteU32(header, 0x14, flags);
        WriteU32(header, 0x38, unchecked((uint)iconIndex));
        WriteU32(header, 0x3C, 1);

        if (environmentTarget is not null)
        {
            byte[] block = new byte[0x314];
            WriteU32(block, 0, 0x314);
            WriteU32(block, 4, 0xA0000001);
            byte[] ansi = Encoding.Latin1.GetBytes(environmentTarget);
            Array.Copy(ansi, 0, block, 8, Math.Min(ansi.Length, 259));
            byte[] unicode = Encoding.Unicode.GetBytes(environmentTarget);
            Array.Copy(unicode, 0, block, 8 + 260, Math.Min(unicode.Length, 518));
            body.Write(block);
            body.Write(new byte[4]);
        }

        byte[] bodyBytes = body.ToArray();
        byte[] result = new byte[header.Length + bodyBytes.Length];
        header.CopyTo(result, 0);
        bodyBytes.CopyTo(result, header.Length);
        return result;
    }

    static byte[] BuildLinkInfo(
        string? localBasePath,
        string? commonPathSuffix,
        string? localBasePathUnicode,
        string? commonPathSuffixUnicode,
        string? networkPath,
        string? networkPathUnicode,
        bool hasLocal,
        bool hasNetwork)
    {
        bool hasUnicode = localBasePathUnicode is not null || commonPathSuffixUnicode is not null;
        int headerSize = hasUnicode ? 0x24 : 0x1C;
        var data = new List<byte>(new byte[headerSize]);

        int volumeIdOffset = 0;
        if (hasLocal)
        {
            volumeIdOffset = data.Count;
            data.AddRange(new byte[16]);
        }

        int localOffset = 0;
        int localUnicodeOffset = 0;
        if (localBasePath is not null)
        {
            localOffset = data.Count;
            AddAnsiZ(data, localBasePath);
        }
        if (localBasePathUnicode is not null)
        {
            localUnicodeOffset = data.Count;
            AddUtf16Z(data, localBasePathUnicode);
        }

        int suffixOffset = 0;
        int suffixUnicodeOffset = 0;
        if (commonPathSuffix is not null)
        {
            suffixOffset = data.Count;
            AddAnsiZ(data, commonPathSuffix);
        }
        if (commonPathSuffixUnicode is not null)
        {
            suffixUnicodeOffset = data.Count;
            AddUtf16Z(data, commonPathSuffixUnicode);
        }

        int networkOffset = 0;
        if (hasNetwork)
        {
            networkOffset = data.Count;
            data.AddRange(BuildCommonNetworkRelativeLink(networkPath, networkPathUnicode));
        }

        byte[] linkInfo = data.ToArray();
        WriteU32(linkInfo, 0, (uint)linkInfo.Length);
        WriteU32(linkInfo, 4, (uint)headerSize);
        uint linkInfoFlags = (hasLocal ? 1u : 0u) | (hasNetwork ? 2u : 0u);
        WriteU32(linkInfo, 8, linkInfoFlags);
        WriteU32(linkInfo, 12, (uint)volumeIdOffset);
        WriteU32(linkInfo, 16, (uint)localOffset);
        WriteU32(linkInfo, 20, (uint)networkOffset);
        WriteU32(linkInfo, 24, (uint)suffixOffset);
        if (headerSize == 0x24)
        {
            WriteU32(linkInfo, 28, (uint)localUnicodeOffset);
            WriteU32(linkInfo, 32, (uint)suffixUnicodeOffset);
        }
        return linkInfo;
    }

    static byte[] BuildCommonNetworkRelativeLink(string? networkPath, string? networkPathUnicode)
    {
        bool hasUnicode = networkPathUnicode is not null;
        int headerSize = hasUnicode ? 0x1C : 0x14;
        var data = new List<byte>(new byte[headerSize]);

        int netNameOffset = data.Count;
        AddAnsiZ(data, networkPath ?? string.Empty);

        int netNameUnicodeOffset = 0;
        if (hasUnicode)
        {
            netNameUnicodeOffset = data.Count;
            AddUtf16Z(data, networkPathUnicode!);
        }

        byte[] cnrl = data.ToArray();
        WriteU32(cnrl, 0, (uint)cnrl.Length);
        WriteU32(cnrl, 4, 0);
        WriteU32(cnrl, 8, (uint)netNameOffset);
        WriteU32(cnrl, 12, 0);
        WriteU32(cnrl, 16, 0);
        if (headerSize == 0x1C)
        {
            WriteU32(cnrl, 20, (uint)netNameUnicodeOffset);
            WriteU32(cnrl, 24, 0);
        }
        return cnrl;
    }

    static void WriteStringData(Stream body, ref uint flags, uint flag, string? value)
    {
        if (value is null) return;
        flags |= flag;
        byte[] bytes = Encoding.Unicode.GetBytes(value);
        WriteU16(body, (ushort)value.Length);
        body.Write(bytes);
    }

    static void AddAnsiZ(List<byte> data, string value)
    {
        data.AddRange(Encoding.Latin1.GetBytes(value));
        data.Add(0);
    }

    static void AddUtf16Z(List<byte> data, string value)
    {
        data.AddRange(Encoding.Unicode.GetBytes(value));
        data.Add(0);
        data.Add(0);
    }

    static void WriteU16(Stream stream, ushort value)
    {
        Span<byte> buffer = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16LittleEndian(buffer, value);
        stream.Write(buffer);
    }

    static void WriteU32(Stream stream, uint value)
    {
        Span<byte> buffer = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(buffer, value);
        stream.Write(buffer);
    }

    static void WriteU16(byte[] buffer, int offset, ushort value) =>
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(offset), value);

    static void WriteU32(byte[] buffer, int offset, uint value) =>
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(offset), value);
}
