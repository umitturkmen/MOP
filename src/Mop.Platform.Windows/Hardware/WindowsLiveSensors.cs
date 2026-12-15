using System.Diagnostics;
using System.Text;
using System.Text.Json.Serialization;
using Mop.Core.Hardware;

namespace Mop.Platform.Windows.Hardware;

internal sealed record RawSensorDto(string? Name, string? Kind, double Value, string? Unit);

[JsonSerializable(typeof(RawSensorDto[]))]
internal sealed partial class LiveSensorsJsonContext : JsonSerializerContext;

/// <summary>
/// Sürücü kurmadan Windows WMI/CIM (ThermalZone, Win32_Processor, Win32_Fan, Win32_VoltageProbe),
/// varsa NVIDIA nvidia-smi ve varsa LibreHardwareMonitor WMI köprüsünden canlı sensör okur.
/// </summary>
public sealed class WindowsLiveSensors : ILiveSensorReader
{
    private const string SensorScript =
        "$out = New-Object System.Collections.Generic.List[object]; " +
        // 1. LibreHardwareMonitor / OpenHardwareMonitor WMI köprüsü (varsa en ayrıntılı CPU çekirdek/fan/voltaj)
        "foreach ($ns in @('root\\LibreHardwareMonitor','root\\OpenHardwareMonitor')) { " +
        "  try { $lhm = Get-CimInstance -Namespace $ns -ClassName Sensor -ErrorAction Stop | Where-Object { $_.SensorType -in @('Temperature','Fan','Voltage') -and $_.Value -ne $null }; " +
        "    foreach ($s in $lhm) { " +
        "      $u = if ($s.SensorType -eq 'Temperature') {'°C'} elseif ($s.SensorType -eq 'Fan') {'RPM'} else {'V'}; " +
        "      $out.Add([pscustomobject]@{ Name=[string]$s.Name; Kind=[string]$s.SensorType; Value=[double]$s.Value; Unit=$u }) " +
        "    }; if ($lhm.Count -gt 0) { break } } catch {} " +
        "}; " +
        // 2. Windows yerleşik termal bölgeler (yönetici gerektirmez)
        "try { foreach ($tz in @(Get-CimInstance Win32_PerfFormattedData_Counters_ThermalZoneInformation -ErrorAction Stop)) { " +
        "  if ($tz.Temperature -gt 200) { $out.Add([pscustomobject]@{ Name=\"Thermal ($($tz.Name))\"; Kind='TemperatureK'; Value=[double]$tz.Temperature; Unit='°C' }) } " +
        "} } catch {}; " +
        // 3. CPU yükü, saat hızı ve çekirdek voltajı
        "try { foreach ($cpu in @(Get-CimInstance Win32_Processor -ErrorAction Stop)) { " +
        "  if ($cpu.LoadPercentage -ne $null) { $out.Add([pscustomobject]@{ Name='CPU'; Kind='Load'; Value=[double]$cpu.LoadPercentage; Unit='%' }) }; " +
        "  if ($cpu.CurrentClockSpeed -gt 0) { $out.Add([pscustomobject]@{ Name='CPU'; Kind='Clock'; Value=[double]$cpu.CurrentClockSpeed; Unit='MHz' }) }; " +
        "  if ($cpu.CurrentVoltage -gt 0) { $out.Add([pscustomobject]@{ Name='CPU'; Kind='CpuVoltageRaw'; Value=[double]$cpu.CurrentVoltage; Unit='V' }) } " +
        "} } catch {}; " +
        // 4. Fanlar ve voltaj probları (anakart raporluyorsa)
        "try { foreach ($f in @(Get-CimInstance Win32_Fan -ErrorAction Stop)) { " +
        "  if ($f.DesiredSpeed -gt 0) { $out.Add([pscustomobject]@{ Name=[string]$f.Name; Kind='Fan'; Value=[double]$f.DesiredSpeed; Unit='RPM' }) } " +
        "} } catch {}; " +
        "try { foreach ($v in @(Get-CimInstance Win32_VoltageProbe -ErrorAction Stop)) { " +
        "  if ($v.CurrentReading -gt 0) { $out.Add([pscustomobject]@{ Name=[string]$v.Name; Kind='Voltage'; Value=([double]$v.CurrentReading / 1000.0); Unit='V' }) } " +
        "} } catch {}; " +
        "ConvertTo-Json -Compress -InputObject @($out)";

    public async Task<IReadOnlyList<SensorReading>> ReadAsync(CancellationToken cancellationToken = default)
    {
        var cimTask = PowerShellJson.RunAsync(SensorScript, LiveSensorsJsonContext.Default.RawSensorDtoArray, cancellationToken);
        var gpuTask = ReadNvidiaSmiAsync(cancellationToken);

        var raw = await cimTask ?? [];
        var gpu = await gpuTask;

        var list = new List<SensorReading>(raw.Length + gpu.Count);
        foreach (var item in raw)
        {
            var name = string.IsNullOrWhiteSpace(item.Name) ? "Sensor" : item.Name.Trim();
            switch (item.Kind)
            {
                case "Temperature" when item.Value is >= 1 and <= 130:
                    list.Add(new SensorReading(name, SensorKind.Temperature, Math.Round(item.Value, 1), "°C"));
                    break;
                case "TemperatureK":
                    if (LiveSensorsParser.KelvinToCelsius(item.Value) is { } c)
                        list.Add(new SensorReading(name, SensorKind.Temperature, c, "°C"));
                    break;
                case "Fan" when item.Value >= 0:
                    list.Add(new SensorReading(name, SensorKind.Fan, Math.Round(item.Value, 0), item.Unit ?? "RPM"));
                    break;
                case "Voltage" when item.Value is > 0 and < 30:
                    list.Add(new SensorReading(name, SensorKind.Voltage, Math.Round(item.Value, 2), "V"));
                    break;
                case "CpuVoltageRaw":
                    if (LiveSensorsParser.DecodeProcessorVoltage((int)item.Value) is { } v)
                        list.Add(new SensorReading(name, SensorKind.Voltage, v, "V"));
                    break;
                case "Clock" when item.Value > 0:
                    list.Add(new SensorReading(name, SensorKind.Clock, item.Value, "MHz"));
                    break;
                case "Load" when item.Value is >= 0 and <= 100:
                    list.Add(new SensorReading(name, SensorKind.Load, item.Value, "%"));
                    break;
            }
        }

        list.AddRange(gpu);
        return list.OrderBy(s => s.Kind).ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static async Task<IReadOnlyList<SensorReading>> ReadNvidiaSmiAsync(CancellationToken ct)
    {
        var exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "nvidia-smi.exe");
        if (!File.Exists(exe))
            exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "NVIDIA Corporation", "NVSMI", "nvidia-smi.exe");
        if (!File.Exists(exe))
            return [];

        try
        {
            var psi = new ProcessStartInfo(exe)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
            };
            psi.ArgumentList.Add("--query-gpu=name,temperature.gpu,fan.speed,power.draw,clocks.current.graphics");
            psi.ArgumentList.Add("--format=csv,noheader,nounits");

            using var proc = Process.Start(psi);
            if (proc is null)
                return [];
            var text = await proc.StandardOutput.ReadToEndAsync(ct);
            await proc.WaitForExitAsync(ct);
            return proc.ExitCode == 0 ? LiveSensorsParser.ParseNvidiaSmiCsv(text) : [];
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or OperationCanceledException)
        {
            return [];
        }
    }
}
