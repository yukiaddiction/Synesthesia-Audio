using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Synesthesia_Audio.Services.Storage;

#if WINDOWS
/// <summary>
/// Minimal crypt32 DPAPI wrapper. Unpackaged desktop builds have no package identity for MAUI SecureStorage,
/// but DPAPI and a plain file need none.
/// </summary>
internal static class WindowsDpapi
{
    private const int CryptProtectUiForbidden = 0x1;

    // DPAPI's default scope is "same user", so without app-specific entropy any process of this user could decrypt
    // the blobs; with it a stolen container file is not enough on its own.
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("SynesthesiaAudio.SecureStore.v1");

    public static byte[] Protect(byte[] data)
    {
        var input = CreateInputBlob(data);
        var entropyBlob = CreateInputBlob(Entropy);
        var entropyPtr = AllocBlobStruct(ref entropyBlob);
        var output = default(NativeDataBlob);
        try
        {
            if (!CryptProtectData(ref input, null, entropyPtr, IntPtr.Zero, IntPtr.Zero,
                    CryptProtectUiForbidden, ref output))
                throw new CryptographicException($"CryptProtectData failed (Win32 error {Marshal.GetLastWin32Error()}).");
            return CopyBlobBytes(output);
        }
        finally
        {
            if (entropyPtr != IntPtr.Zero) Marshal.FreeHGlobal(entropyPtr);
            FreeBlobBuffer(ref input, ownedByOs: false);
            FreeBlobBuffer(ref entropyBlob, ownedByOs: false);
            FreeBlobBuffer(ref output, ownedByOs: true);
        }
    }

    public static byte[] Unprotect(byte[] data)
    {
        try
        {
            return UnprotectCore(data, useEntropy: true);
        }
        catch (CryptographicException)
        {
            // Migration path: blobs written before entropy was added; the next save re-protects them with it.
            return UnprotectCore(data, useEntropy: false);
        }
    }

    private static byte[] UnprotectCore(byte[] data, bool useEntropy)
    {
        var input = CreateInputBlob(data);
        var entropyBlob = useEntropy ? CreateInputBlob(Entropy) : default;
        var entropyPtr = useEntropy ? AllocBlobStruct(ref entropyBlob) : IntPtr.Zero;
        var output = default(NativeDataBlob);
        try
        {
            if (!CryptUnprotectData(ref input, IntPtr.Zero, entropyPtr, IntPtr.Zero, IntPtr.Zero,
                    CryptProtectUiForbidden, ref output))
                throw new CryptographicException($"CryptUnprotectData failed (Win32 error {Marshal.GetLastWin32Error()}).");
            return CopyBlobBytes(output);
        }
        finally
        {
            if (entropyPtr != IntPtr.Zero) Marshal.FreeHGlobal(entropyPtr);
            FreeBlobBuffer(ref input, ownedByOs: false);
            FreeBlobBuffer(ref entropyBlob, ownedByOs: false);
            FreeBlobBuffer(ref output, ownedByOs: true);
        }
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptProtectData(ref NativeDataBlob pDataIn, string? szDataDescr, IntPtr pOptionalEntropy,
        IntPtr pvReserved, IntPtr pPromptStruct, int dwFlags, ref NativeDataBlob pDataOut);

    [DllImport("crypt32.dll", SetLastError = true)]
    private static extern bool CryptUnprotectData(ref NativeDataBlob pDataIn, IntPtr ppszDataDescr, IntPtr pOptionalEntropy,
        IntPtr pvReserved, IntPtr pPromptStruct, int dwFlags, ref NativeDataBlob pDataOut);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr hMem);

    // Exact Win32 CRYPT_INTEGER_BLOB / DATA_BLOB layout with no extra managed fields.
    [StructLayout(LayoutKind.Sequential)]
    private struct NativeDataBlob
    {
        public uint CbData;
        public IntPtr PbData;
    }

    private static NativeDataBlob CreateInputBlob(byte[] data)
    {
        if (data.Length == 0) return default;
        var ptr = Marshal.AllocHGlobal(data.Length);
        Marshal.Copy(data, 0, ptr, data.Length);
        return new NativeDataBlob { CbData = (uint)data.Length, PbData = ptr };
    }

    private static IntPtr AllocBlobStruct(ref NativeDataBlob blob)
    {
        var ptr = Marshal.AllocHGlobal(Marshal.SizeOf<NativeDataBlob>());
        Marshal.StructureToPtr(blob, ptr, fDeleteOld: false);
        return ptr;
    }

    private static byte[] CopyBlobBytes(NativeDataBlob blob)
    {
        if (blob.PbData == IntPtr.Zero || blob.CbData == 0) return Array.Empty<byte>();
        var result = new byte[blob.CbData];
        Marshal.Copy(blob.PbData, result, 0, (int)blob.CbData);
        return result;
    }

    private static void FreeBlobBuffer(ref NativeDataBlob blob, bool ownedByOs)
    {
        if (blob.PbData == IntPtr.Zero) return;

        // Zero unmanaged memory before releasing so plaintext secrets do not linger in the heap.
        if (blob.CbData > 0)
        {
            var zeros = new byte[Math.Min((int)blob.CbData, 4096)];
            int offset = 0;
            int total = (int)blob.CbData;
            while (offset < total)
            {
                int chunk = Math.Min(zeros.Length, total - offset);
                Marshal.Copy(zeros, 0, IntPtr.Add(blob.PbData, offset), chunk);
                offset += chunk;
            }
        }

        if (ownedByOs) LocalFree(blob.PbData);
        else Marshal.FreeHGlobal(blob.PbData);

        blob.PbData = IntPtr.Zero;
        blob.CbData = 0;
    }
}
#endif
