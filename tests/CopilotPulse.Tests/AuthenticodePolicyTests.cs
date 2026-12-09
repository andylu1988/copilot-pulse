using System.IO;
using Xunit;

namespace CopilotPulse.Tests;

public sealed class AuthenticodePolicyTests
{
    private const string SubjectA = "CN=Copilot Pulse Publisher, O=Andy Lu";
    private const string SubjectB = "CN=Different Publisher, O=Untrusted";

    [Fact]
    public void SignedAppAcceptsMatchingValidInstallerAndRejectsOthers()
    {
        var signedApp = new AuthenticodeStatus(true, true, SubjectA, "THUMB1", 0);
        var matchingInstaller = new AuthenticodeStatus(true, true, SubjectA, "THUMB2", 0);
        var differentSubject = new AuthenticodeStatus(true, true, SubjectB, "THUMB3", 0);
        var unsignedInstaller = new AuthenticodeStatus(false, false, null, null, unchecked((int)0x800B0100));
        var tamperedInstaller = new AuthenticodeStatus(true, false, SubjectA, "THUMB1", unchecked((int)0x80096010));

        AuthenticodePolicy.EnsureUpdateSignatureCompatible(signedApp, matchingInstaller);

        Assert.Throws<InvalidDataException>(() =>
            AuthenticodePolicy.EnsureUpdateSignatureCompatible(signedApp, unsignedInstaller));
        Assert.Throws<InvalidDataException>(() =>
            AuthenticodePolicy.EnsureUpdateSignatureCompatible(signedApp, differentSubject));
        Assert.Throws<InvalidDataException>(() =>
            AuthenticodePolicy.EnsureUpdateSignatureCompatible(signedApp, tamperedInstaller));
    }

    [Fact]
    public void UnsignedAppPermitsUnsignedOrValidSignedUpgradeAndRejectsTamperedSignature()
    {
        var unsignedApp = new AuthenticodeStatus(false, false, null, null, unchecked((int)0x800B0100));
        var unsignedInstaller = new AuthenticodeStatus(false, false, null, null, unchecked((int)0x800B0100));
        var validSignedInstaller = new AuthenticodeStatus(true, true, SubjectA, "THUMB1", 0);
        var invalidSignedInstaller = new AuthenticodeStatus(true, false, SubjectA, "THUMB1", unchecked((int)0x80096010));

        AuthenticodePolicy.EnsureUpdateSignatureCompatible(unsignedApp, unsignedInstaller);
        AuthenticodePolicy.EnsureUpdateSignatureCompatible(unsignedApp, validSignedInstaller);

        Assert.Throws<InvalidDataException>(() =>
            AuthenticodePolicy.EnsureUpdateSignatureCompatible(unsignedApp, invalidSignedInstaller));
    }

    [Fact]
    public void InspectHandlesMissingOrNonWindowsFilesSafely()
    {
        var status = AuthenticodePolicy.Inspect("/nonexistent/path/CopilotPulse-Setup.exe");
        Assert.False(status.IsSigned);
        Assert.False(status.IsValid);
    }
}
