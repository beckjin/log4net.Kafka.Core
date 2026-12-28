using log4net.Core;
using System;
using System.IO;
using System.Net;
using System.Text.Json;
using Xunit;

namespace log4net.Kafka.Core.Tests;

public class KafkaLogLayoutTests
{
    [Fact]
    public void KeepsTheJsonSchemaAndUsesTheOriginalEventTime()
    {
        const string message = "第一行\n\"quoted\"";
        var time = DateTimeOffset.FromUnixTimeMilliseconds(1_600_000_000_123);
        var entry = new LoggingEvent(new LoggingEventData
        {
            TimeStampUtc = time.UtcDateTime,
            LoggerName = "orders",
            Level = Level.Warn,
            Message = message
        });
        var layout = new KafkaLogLayout { AppId = "checkout" };
        layout.ActivateOptions();
        using var writer = new StringWriter();
        layout.Format(writer, entry);

        using var json = JsonDocument.Parse(writer.ToString());
        var log = json.RootElement;
        Assert.Equal(time.ToUnixTimeMilliseconds(), log.GetProperty("log_timestamp").GetInt64());
        Assert.Equal("checkout", log.GetProperty("app_id").GetString());
        Assert.Equal(Dns.GetHostName(), log.GetProperty("host_name").GetString());
        Assert.Equal("WARN", log.GetProperty("level").GetString());
        Assert.Equal("orders", log.GetProperty("logger_name").GetString());
        Assert.Equal(message, log.GetProperty("message").GetString());
        Assert.Equal(JsonValueKind.Null, log.GetProperty("exception").ValueKind);
    }

    [Fact]
    public void SerializesExceptionDetailsWithoutAppendingPlainText()
    {
        var layout = new KafkaLogLayout();
        Assert.False(layout.IgnoresException);
        static void FailOrder() => throw new InvalidOperationException("bad order");
        var error = Assert.Throws<InvalidOperationException>(FailOrder);
        var entry = new LoggingEvent(typeof(KafkaLogLayoutTests), null, "orders", Level.Error, "failed", error);
        using var writer = new StringWriter();
        layout.Format(writer, entry);

        using var json = JsonDocument.Parse(writer.ToString());
        var exception = json.RootElement.GetProperty("exception");
        Assert.Equal(typeof(InvalidOperationException).FullName, exception.GetProperty("name").GetString());
        Assert.Equal("bad order", exception.GetProperty("message").GetString());
        Assert.Equal(error.StackTrace, exception.GetProperty("stack_trace").GetString());
    }
}
