using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using XdLauncher.Core;

namespace XdLauncher.Infrastructure;

[SupportedOSPlatform("windows")]
public sealed class DpapiSecureStore : ISecureStore
{
    public byte[] Protect(byte[] plaintext)
    {
        ArgumentNullException.ThrowIfNull(plaintext);
        var input = CreateBlob(plaintext);
        try
        {
            if (!CryptProtectData(ref input, "XD Launcher", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, out var output))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            return CopyAndFree(output);
        }
        finally
        {
            if (input.pbData != IntPtr.Zero)
                Marshal.FreeHGlobal(input.pbData);
        }
    }

    public byte[] Unprotect(byte[] protectedData)
    {
        ArgumentNullException.ThrowIfNull(protectedData);
        var input = CreateBlob(protectedData);
        try
        {
            if (!CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, out var output))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            return CopyAndFree(output);
        }
        finally
        {
            if (input.pbData != IntPtr.Zero)
                Marshal.FreeHGlobal(input.pbData);
        }
    }

    public string ProtectText(string plaintext)
        => Convert.ToBase64String(Protect(System.Text.Encoding.UTF8.GetBytes(plaintext)));

    public string? UnprotectText(string? protectedText)
    {
        if (string.IsNullOrWhiteSpace(protectedText))
            return null;
        return System.Text.Encoding.UTF8.GetString(Unprotect(Convert.FromBase64String(protectedText)));
    }

    private static DataBlob CreateBlob(byte[] data)
    {
        var blob = new DataBlob { cbData = data.Length, pbData = Marshal.AllocHGlobal(data.Length) };
        Marshal.Copy(data, 0, blob.pbData, data.Length);
        return blob;
    }

    private static byte[] CopyAndFree(DataBlob blob)
    {
        try
        {
            var result = new byte[blob.cbData];
            Marshal.Copy(blob.pbData, result, 0, blob.cbData);
            return result;
        }
        finally
        {
            if (blob.pbData != IntPtr.Zero)
                LocalFree(blob.pbData);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        public int cbData;
        public IntPtr pbData;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptProtectData(ref DataBlob pDataIn, string? description, IntPtr optionalEntropy,
        IntPtr reserved, IntPtr promptStruct, int flags, out DataBlob pDataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptUnprotectData(ref DataBlob pDataIn, IntPtr description, IntPtr optionalEntropy,
        IntPtr reserved, IntPtr promptStruct, int flags, out DataBlob pDataOut);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr LocalFree(IntPtr handle);
}
