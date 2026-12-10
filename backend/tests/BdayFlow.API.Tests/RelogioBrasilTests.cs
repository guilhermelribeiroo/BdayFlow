using BdayFlow.API.Time;
using Xunit;

namespace BdayFlow.API.Tests;

public class RelogioBrasilTests
{
    [Fact]
    public void Data_local_usa_o_fuso_de_brasilia()
    {
        var relogio = new RelogioBrasil();

        var utc = new DateTimeOffset(2026, 12, 8, 1, 0, 0, TimeSpan.Zero);
        var local = TimeZoneInfo.ConvertTime(utc, relogio.LocalTimeZone);

        // 01h UTC do dia 08 ainda é 22h do dia 07 no Brasil.
        Assert.Equal(7, local.Day);
        Assert.Equal(22, local.Hour);
        Assert.Equal(TimeSpan.FromHours(-3), local.Offset);
    }
}
