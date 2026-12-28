using log4net.Core;
using System;
using System.Collections.Concurrent;
using Xunit;

namespace log4net.Kafka.Core.Tests;

public class KafkaAppenderTests
{
    [Theory]
    [InlineData(null, null, "Broker")]
    [InlineData(" ", "topic", "Broker")]
    [InlineData("localhost:9092", null, "Topic")]
    [InlineData("localhost:9092", " ", "Topic")]
    public void InvalidSettingsReportTheCauseOnceAndDisableSending(string broker, string topic, string missing)
    {
        var errors = new RecordingErrorHandler();
        var appender = new KafkaAppender
        {
            ErrorHandler = errors,
            Layout = new KafkaLogLayout(),
            KafkaSettings = broker == null ? null : new KafkaSettings { Broker = broker, Topic = topic }
        };

        appender.ActivateOptions();
        appender.DoAppend(new LoggingEvent(typeof(KafkaAppenderTests), null, "test", Level.Info, "ignored", null));
        appender.Close();

        Assert.Contains(missing, Assert.Single(errors.Messages));
    }

    [Fact]
    public void MissingLayoutReportsAConfigurationError()
    {
        var errors = new RecordingErrorHandler();
        var appender = new KafkaAppender
        {
            ErrorHandler = errors,
            KafkaSettings = new KafkaSettings { Broker = "localhost:9092", Topic = "test" }
        };

        appender.ActivateOptions();
        appender.Close();

        Assert.Contains("layout", Assert.Single(errors.Messages));
    }
}

internal sealed class RecordingErrorHandler : IErrorHandler
{
    public ConcurrentQueue<string> Messages { get; } = new();
    public void Error(string message) => Messages.Enqueue(message);
    public void Error(string message, Exception exception) => Error(message);
    public void Error(string message, Exception exception, ErrorCode errorCode) => Error(message);
}
