using System.Globalization;
using System.Threading;
using RigVitals.Services;

namespace RigVitals.Tests;

public class CsvLogTests
{
    [Fact]
    public void FormatRow_Value_IsCultureInvariant()
    {
        CultureInfo original = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
            string row = SessionLoggerService.FormatRow(
                "2026-12-20 12:00:00.000", "CPU", "CPU Package", "Temperature", 1234.56, "°C");

            Assert.Contains("1234.56", row);
            Assert.DoesNotContain("1234,56", row);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = original;
        }
    }

    [Fact]
    public void FormatRow_NullValue_ProducesEmptyField()
    {
        string row = SessionLoggerService.FormatRow(
            "2026-12-20 12:00:00.000", "GPU", "GPU Core", "Temperature", null, "°C");

        string[] fields = SplitCsvRow(row);
        Assert.Equal(6, fields.Length);
        Assert.Equal(string.Empty, fields[4]);
    }

    [Fact]
    public void FormatRow_NaNValue_ProducesEmptyField()
    {
        string row = SessionLoggerService.FormatRow(
            "2026-12-20 12:00:00.000", "GPU", "GPU Core", "Temperature", double.NaN, "°C");

        Assert.Equal(string.Empty, SplitCsvRow(row)[4]);
    }

    [Fact]
    public void FormatRow_EscapesCommasAndQuotes()
    {
        string row = SessionLoggerService.FormatRow(
            "2026-12-20 12:00:00.000", "Vendor, Inc.", "Sensor \"A\"", "Temperature", 10, "");

        string[] fields = SplitCsvRow(row);
        Assert.Equal("Vendor, Inc.", fields[1]);
        Assert.Equal("Sensor \"A\"", fields[2]);
    }

    [Fact]
    public void FormatRow_ProducesSixFields()
    {
        string row = SessionLoggerService.FormatRow(
            "2026-12-20 12:00:00.000", "Motherboard", "Temperature #1", "Temperature", 42.0, "°C");

        string[] fields = SplitCsvRow(row);
        Assert.Equal(6, fields.Length);
        Assert.Equal("42", fields[4]); // "R" round-trip formatting drops trailing zero
        Assert.Equal("°C", fields[5]);
    }

    [Fact]
    public void HeaderRow_HasExpectedColumns()
    {
        string[] fields = SessionLoggerService.HeaderRow.Split(',');
        Assert.Equal(new[] { "timestamp_utc", "hardware", "sensor", "sensor_type", "value", "unit" }, fields);
    }

    /// <summary>Minimal RFC-4180 splitter for test assertions.</summary>
    private static string[] SplitCsvRow(string row)
    {
        var fields = new List<string>();
        var current = new System.Text.StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < row.Length; i++)
        {
            char c = row[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < row.Length && row[i + 1] == '"')
                    {
                        current.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    current.Append(c);
                }
            }
            else if (c == '"')
            {
                inQuotes = true;
            }
            else if (c == ',')
            {
                fields.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }

        fields.Add(current.ToString());
        return [.. fields];
    }
}