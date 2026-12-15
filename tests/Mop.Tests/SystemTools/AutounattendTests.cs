using System.Xml.Linq;
using Mop.Core.SystemTools;
using Xunit;

namespace Mop.Tests.SystemTools;

public sealed class AutounattendTests
{
    [Fact]
    public void Generate_produces_valid_unattend_xml_with_selected_options()
    {
        var xml = AutounattendGenerator.Generate(new AutounattendOptions
        {
            Language = "tr-TR",
            LocalUsername = "Umit",
            ComputerName = "MOP-PC",
            BypassMicrosoftAccount = true,
            SkipOobePrivacy = true,
            DisableTelemetry = true,
            RemoveBloatApps = true,
            DisableBitLocker = true,
            BypassWin11Requirements = true,
        });

        var doc = XDocument.Parse(xml);
        Assert.Equal("unattend", doc.Root?.Name.LocalName);
        Assert.Contains("tr-TR", xml);
        Assert.Contains("BypassNRO", xml);
        Assert.Contains("BypassTPMCheck", xml);
        Assert.Contains("AllowTelemetry", xml);
        Assert.Contains("PreventDeviceEncryption", xml);
        Assert.Contains("Remove-AppxProvisionedPackage", xml);
        Assert.Contains("<Name>Umit</Name>", xml);
        Assert.Contains("<ComputerName>MOP-PC</ComputerName>", xml);
        Assert.Contains("<ProtectYourPC>3</ProtectYourPC>", xml);
    }

    [Fact]
    public void Generate_omits_optional_blocks_when_disabled()
    {
        var xml = AutounattendGenerator.Generate(new AutounattendOptions
        {
            Language = "en-US",
            BypassMicrosoftAccount = false,
            SkipOobePrivacy = false,
            DisableTelemetry = false,
            RemoveBloatApps = false,
            DisableBitLocker = false,
            BypassWin11Requirements = false,
        });

        _ = XDocument.Parse(xml);
        Assert.DoesNotContain("BypassTPMCheck", xml);
        Assert.DoesNotContain("BypassNRO", xml);
        Assert.DoesNotContain("AllowTelemetry", xml);
        Assert.DoesNotContain("Remove-AppxProvisionedPackage", xml);
    }
}
