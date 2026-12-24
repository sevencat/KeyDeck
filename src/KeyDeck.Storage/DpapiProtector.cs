using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace KeyDeck.Storage;

/// <summary>Windows DPAPI (current-user scope) wrapper; plaintext never touches disk.</summary>
public static unsafe partial class DpapiProtector
{
    const uint CryptProtectUiForbidden = 0x1;
    static readonly byte[] s_entropy = Encoding.UTF8.GetBytes("KeyDeck.Secrets.v1");

    [StructLayout(LayoutKind.Sequential)]
    struct DataBlob
    {
        public int cbData;
        public byte* pbData;
    }

    [LibraryImport("crypt32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CryptProtectData(
        DataBlob* pDataIn,
        IntPtr szDataDescr,
        DataBlob* pOptionalEntropy,
        IntPtr pvReserved,
        IntPtr pPromptStruct,
        uint dwFlags,
        DataBlob* pDataOut);

    [LibraryImport("crypt32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CryptUnprotectData(
        DataBlob* pDataIn,
        IntPtr ppszDataDescr,
        DataBlob* pOptionalEntropy,
        IntPtr pvReserved,
        IntPtr pPromptStruct,
        uint dwFlags,
        DataBlob* pDataOut);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial IntPtr LocalFree(IntPtr hMem);

    public static byte[] Protect(byte[] plaintext)
    {
        ArgumentNullException.ThrowIfNull(plaintext);
        return Transform(plaintext, protect: true);
    }

    public static byte[] Unprotect(byte[] protectedBlob)
    {
        ArgumentNullException.ThrowIfNull(protectedBlob);
        if (protectedBlob.Length == 0)
            throw new CryptographicException("DPAPI payload is empty.");
        return Transform(protectedBlob, protect: false);
    }

    static byte[] Transform(byte[] input, bool protect)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("DPAPI is only available on Windows.");

        byte[]? output = null;
        DataBlob outBlob = default;
        fixed (byte* inputPtr = input)
        fixed (byte* entropyPtr = s_entropy)
        {
            var inBlob = new DataBlob { cbData = input.Length, pbData = inputPtr };
            var entropy = new DataBlob { cbData = s_entropy.Length, pbData = entropyPtr };
            bool succeeded = protect
                ? CryptProtectData(&inBlob, IntPtr.Zero, &entropy, IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, &outBlob)
                : CryptUnprotectData(&inBlob, IntPtr.Zero, &entropy, IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, &outBlob);

            if (!succeeded)
            {
                int error = Marshal.GetLastWin32Error();
                throw new CryptographicException(
                    $"DPAPI {(protect ? "protect" : "unprotect")} failed (Win32 error {error}: {new Win32Exception(error).Message}).");
            }

            try
            {
                output = new byte[outBlob.cbData];
                if (outBlob.cbData > 0)
                    Marshal.Copy((IntPtr)outBlob.pbData, output, 0, outBlob.cbData);
            }
            finally
            {
                if (outBlob.pbData != null)
                {
                    if (outBlob.cbData > 0)
                        CryptographicOperations.ZeroMemory(new Span<byte>(outBlob.pbData, outBlob.cbData));
                    LocalFree((IntPtr)outBlob.pbData);
                }
            }
        }

        return output!;
    }
}
