namespace Mop.Core.Abstractions;

/// <summary>Ana sayfada gösterilen temel sistem bilgisi.</summary>
public sealed record SystemSummary(
    string OsName,
    string OsVersion,
    string Architecture,
    string MachineName,
    bool IsElevated);

public interface ISystemInfo
{
    SystemSummary GetSummary();
}
