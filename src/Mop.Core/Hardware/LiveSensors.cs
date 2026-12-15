using System.Globalization;

namespace Mop.Core.Hardware;

public enum SensorKind
{
    Temperature,
    Fan,
    Voltage,
    Power,
    Clock,
    Load,
}

public sealed record SensorReading(string Name, SensorKind Kind, double Value, string Unit)
{
    public string Formatted => Unit switch
    {
        "°C" => $"{Value:N1} °C",
        "V" => $"{Value:N2} V",
        "W" => $"{Value:N1} W",
        "RPM" => $"{Value:N0} RPM",
        "MHz" => $"{Value:N0} MHz",
        "%" => $"%{Value:N0}",
        _ => $"{Value:N1} {Unit}",
    };
}

public interface ILiveSensorReader
{
    Task<IReadOnlyList<SensorReading>> ReadAsync(CancellationToken cancellationToken = default);
}

/// <summary>WMI/ACPI, SMBIOS ve nvidia-smi ham sensör değerlerini okunabilir birimlere çevirir.</summary>
public static class LiveSensorsParser
{
    public static double? KelvinToCelsius(double kelvin)
    {
        var c = kelvin - 273.15;
        return c is >= 1.0 and <= 130.0 ? Math.Round(c, 1) : null;
    }

    public static double? DeciKelvinToCelsius(double deciKelvin) => KelvinToCelsius(deciKelvin / 10.0);

    /// <summary>Win32_Processor.CurrentVoltage: SMBIOS'a göre 0.1V birimleriyle döner.</summary>
    public static double? DecodeProcessorVoltage(int rawVoltage)
    {
        if (rawVoltage <= 0)
            return null;
        var volts = rawVoltage / 10.0;
        return volts is >= 0.4 and <= 2.5 ? Math.Round(volts, 2) : null;
    }

    /// <summary>nvidia-smi --query-gpu=name,temperature.gpu,fan.speed,power.draw,clocks.current.graphics --format=csv,noheader,nounits</summary>
    public static IReadOnlyList<SensorReading> ParseNvidiaSmiCsv(string output)
    {
        var list = new List<SensorReading>();
        if (string.IsNullOrWhiteSpace(output))
            return list;

        foreach (var raw in output.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = raw.Split(',', StringSplitOptions.TrimEntries);
            if (parts.Length < 2)
                continue;
            var gpuName = parts[0];
            if (TryParseDouble(parts[1], out var temp) && temp is >= 1 and <= 125)
                list.Add(new SensorReading($"{gpuName} (GPU)", SensorKind.Temperature, temp, "°C"));
            if (parts.Length >= 3 && TryParseDouble(parts[2], out var fan) && fan is >= 0 and <= 100)
                list.Add(new SensorReading($"{gpuName} Fan", SensorKind.Fan, fan, "%"));
            if (parts.Length >= 4 && TryParseDouble(parts[3], out var power) && power is > 0 and < 1000)
                list.Add(new SensorReading($"{gpuName} Power", SensorKind.Power, power, "W"));
            if (parts.Length >= 5 && TryParseDouble(parts[4], out var clock) && clock > 0)
                list.Add(new SensorReading($"{gpuName} Clock", SensorKind.Clock, clock, "MHz"));
        }
        return list;
    }

    private static bool TryParseDouble(string text, out double value) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
}
