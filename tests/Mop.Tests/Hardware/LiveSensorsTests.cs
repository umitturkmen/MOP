using Mop.Core.Hardware;
using Xunit;

namespace Mop.Tests.Hardware;

public sealed class LiveSensorsTests
{
    [Fact]
    public void Kelvin_and_DeciKelvin_conversions_filter_out_of_range_values()
    {
        Assert.Equal(45.0, LiveSensorsParser.KelvinToCelsius(318.15));
        Assert.Equal(52.0, LiveSensorsParser.DeciKelvinToCelsius(3251.5));
        Assert.Null(LiveSensorsParser.KelvinToCelsius(0));
        Assert.Null(LiveSensorsParser.KelvinToCelsius(900));
    }

    [Fact]
    public void DecodeProcessorVoltage_converts_tenths_of_volt()
    {
        Assert.Equal(1.2, LiveSensorsParser.DecodeProcessorVoltage(12));
        Assert.Null(LiveSensorsParser.DecodeProcessorVoltage(0));
    }

    [Fact]
    public void ParseNvidiaSmiCsv_extracts_gpu_temp_fan_power_and_clock()
    {
        const string csv = "NVIDIA GeForce RTX 4070, 48, 35, 28.4, 2100\r\n";
        var readings = LiveSensorsParser.ParseNvidiaSmiCsv(csv);

        Assert.Equal(4, readings.Count);
        Assert.Equal(SensorKind.Temperature, readings[0].Kind);
        Assert.Equal("48.0 °C", readings[0].Formatted.Replace(',', '.'));
        Assert.Equal(SensorKind.Fan, readings[1].Kind);
        Assert.Equal(SensorKind.Power, readings[2].Kind);
        Assert.Equal(SensorKind.Clock, readings[3].Kind);
    }
}
