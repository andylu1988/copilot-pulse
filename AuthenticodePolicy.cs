using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace CopilotPulse;

public sealed record AuthenticodeStatus(bool IsSigned, bool IsValid, string? Subject, string? Thumbprint, int WinTrustStatus);

public static class AuthenticodePolicy
{
    private const uint WtdUiNone = 2;
    private const uint WtdRevokeNone = 0;
    private const uint WtdChoiceFile = 1;
    private const uint WtdStateActionVerify = 1;
    private const uint WtdStateActionClose = 2;
    private const uint WtdCacheOnlyUrlRetrieval = 0x00001000;
    private const int TrustENoSignature = unchecked((int)0x800B0100);
    private static readonly Guid ActionGenericVerifyV2 = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

    [StructLayout(LayoutKind.Sequential)]
    private struct WinTrustFileInfo
    {
        public uint cbStruct;
        public IntPtr pcwszFilePath;
        public IntPtr hFile;
        public IntPtr pgKnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WinTrustData
    {
        public uint cbStruct;
        public IntPtr pPolicyCallbackData;
        public IntPtr pSIPClientData;
        public uint dwUIChoice;
        public uint fdwRevocationChecks;
        public uint dwUnionChoice;
        public IntPtr pFile;
        public uint dwStateAction;
        public IntPtr hWVTStateData;
        public IntPtr pwszURLReference;
        public uint dwProvFlags;
        public uint dwUIContext;
        public IntPtr pSignatureSettings;
    }

    [DllImport("wintrust.dll", ExactSpelling = true, SetLastError = false, CharSet = CharSet.Unicode)]
    private static extern int WinVerifyTrust(IntPtr hwnd, ref Guid pgActionID, ref WinTrustData pWVTData);

    public static void EnsureUpdateSignatureCompatible(AuthenticodeStatus currentApp, AuthenticodeStatus candidateInstaller)
    {
        if (currentApp.IsValid && !string.IsNullOrWhiteSpace(currentApp.Subject))
        {
            if (!candidateInstaller.IsValid ||
                !string.Equals(currentApp.Subject, candidateInstaller.Subject, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("Installer Authenticode signature verification failed.");
            }
            return;
        }

        if (candidateInstaller.IsSigned && !candidateInstaller.IsValid)
        {
            throw new InvalidDataException("Installer Authenticode signature is invalid.");
        }
    }

    public static AuthenticodeStatus Inspect(string filePath)
    {
        if (!OperatingSystem.IsWindows())
            return new AuthenticodeStatus(false, false, null, null, 0);

        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return new AuthenticodeStatus(false, false, null, null, TrustENoSignature);

        string fullPath = Path.GetFullPath(filePath);
        IntPtr filePathPtr = IntPtr.Zero;
        IntPtr fileInfoPtr = IntPtr.Zero;
        var trustData = new WinTrustData();
        var action = ActionGenericVerifyV2;

        try
        {
            filePathPtr = Marshal.StringToHGlobalUni(fullPath);
            var fileInfo = new WinTrustFileInfo
            {
                cbStruct = (uint)Marshal.SizeOf<WinTrustFileInfo>(),
                pcwszFilePath = filePathPtr,
                hFile = IntPtr.Zero,
                pgKnownSubject = IntPtr.Zero
            };
            fileInfoPtr = Marshal.AllocHGlobal(Marshal.SizeOf<WinTrustFileInfo>());
            Marshal.StructureToPtr(fileInfo, fileInfoPtr, false);

            trustData = new WinTrustData
            {
                cbStruct = (uint)Marshal.SizeOf<WinTrustData>(),
                dwUIChoice = WtdUiNone,
                fdwRevocationChecks = WtdRevokeNone,
                dwUnionChoice = WtdChoiceFile,
                pFile = fileInfoPtr,
                dwStateAction = WtdStateActionVerify,
                dwProvFlags = WtdCacheOnlyUrlRetrieval
            };

            int status = WinVerifyTrust(new IntPtr(-1), ref action, ref trustData);
            if (status == TrustENoSignature)
                return new AuthenticodeStatus(false, false, null, null, status);

            if (status == 0)
            {
                try
                {
#pragma warning disable SYSLIB0057
                    using var baseCert = X509Certificate.CreateFromSignedFile(fullPath);
#pragma warning restore SYSLIB0057
                    using var cert = new X509Certificate2(baseCert);
                    return new AuthenticodeStatus(true, true, cert.Subject, cert.Thumbprint, 0);
                }
                catch (CryptographicException)
                {
                    return new AuthenticodeStatus(true, false, null, null, unchecked((int)0x80096010));
                }
            }

            return new AuthenticodeStatus(true, false, null, null, status);
        }
        finally
        {
            if (trustData.hWVTStateData != IntPtr.Zero)
            {
                trustData.dwStateAction = WtdStateActionClose;
                _ = WinVerifyTrust(new IntPtr(-1), ref action, ref trustData);
            }
            if (fileInfoPtr != IntPtr.Zero) Marshal.FreeHGlobal(fileInfoPtr);
            if (filePathPtr != IntPtr.Zero) Marshal.FreeHGlobal(filePathPtr);
        }
    }
}
