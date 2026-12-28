using Confluent.Kafka;
using Confluent.Kafka.Admin;
using log4net.Config;
using log4net.Core;
using log4net.Layout;
using log4net.Repository.Hierarchy;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System.Xml;
using Xunit;

namespace log4net.Kafka.Core.Tests;

public class KafkaIntegrationTests
{
    private const string SkipReason = "Set KAFKA_TEST_BROKER to run against a disposable Kafka broker.";
    private static string Broker => Environment.GetEnvironmentVariable("KAFKA_TEST_BROKER");
    public static bool HasBroker => !string.IsNullOrWhiteSpace(Broker);

    [Fact(Skip = SkipReason, SkipUnless = nameof(HasBroker))]
    public Task SampleXmlDeliversMessagesOnExplicitFlushAndShutdown() => WithTopic(topic =>
    {
        var xml = new XmlDocument { XmlResolver = null };
        xml.Load(Path.Combine(AppContext.BaseDirectory, "log4net.config"));
        xml.SelectSingleNode("/log4net/appender/KafkaSettings/broker/@value").Value = Broker;
        xml.SelectSingleNode("/log4net/appender/KafkaSettings/topic/@value").Value = topic;

        var repository = new Hierarchy();
        var errors = new RecordingErrorHandler();
        try
        {
            XmlConfigurator.Configure(repository, xml.DocumentElement);
            var appender = Assert.IsType<KafkaAppender>(Assert.Single(repository.GetAppenders()));
            appender.ErrorHandler = errors;
            var logger = repository.GetLogger("test");
            logger.Log(typeof(KafkaIntegrationTests), Level.Info, "first", null);
            Assert.True(appender.Flush(10000));
            logger.Log(typeof(KafkaIntegrationTests), Level.Error, "last", new InvalidOperationException("bad order"));
        }
        finally
        {
            repository.Shutdown();
        }

        Assert.Empty(errors.Messages);
        using var consumer = new ConsumerBuilder<Ignore, string>(new ConsumerConfig
        {
            BootstrapServers = Broker,
            GroupId = topic,
            EnableAutoCommit = false
        }).Build();
        consumer.Assign(new TopicPartitionOffset(topic, 0, Offset.Beginning));

        using var first = ReadMessage(consumer);
        Assert.Equal("first", first.RootElement.GetProperty("message").GetString());
        Assert.Equal("appid", first.RootElement.GetProperty("app_id").GetString());
        using var last = ReadMessage(consumer);
        Assert.Equal("last", last.RootElement.GetProperty("message").GetString());
        Assert.Equal("bad order", last.RootElement.GetProperty("exception").GetProperty("message").GetString());
    });

    [Fact(Skip = SkipReason, SkipUnless = nameof(HasBroker))]
    public Task BrokerRejectionIsReportedToLog4Net() => WithTopic(topic =>
    {
        var errors = new RecordingErrorHandler();
        var appender = new KafkaAppender
        {
            KafkaSettings = new KafkaSettings { Broker = Broker, Topic = topic },
            Layout = new PatternLayout("%message"),
            ErrorHandler = errors
        };
        try
        {
            appender.ActivateOptions();
            var message = new string('x', 4096);
            appender.DoAppend(new LoggingEvent(typeof(KafkaIntegrationTests), null, "test", Level.Info, message, null));
            Assert.False(appender.Flush(10000));
            Assert.Contains(topic, Assert.Single(errors.Messages));
            Assert.True(appender.Flush(10000));
        }
        finally
        {
            appender.Close();
        }
    });

    private static JsonDocument ReadMessage(IConsumer<Ignore, string> consumer)
    {
        var record = consumer.Consume(TimeSpan.FromSeconds(10));
        Assert.NotNull(record);
        return JsonDocument.Parse(record.Message.Value);
    }

    private static async Task WithTopic(Action<string> test)
    {
        var topic = $"log4net-test-{Guid.NewGuid():N}";
        using var admin = new AdminClientBuilder(new AdminClientConfig { BootstrapServers = Broker }).Build();
        var spec = new TopicSpecification
        {
            Name = topic,
            NumPartitions = 1,
            ReplicationFactor = 1,
            Configs = new Dictionary<string, string> { ["max.message.bytes"] = "2048" }
        };
        await admin.CreateTopicsAsync([spec], new CreateTopicsOptions { RequestTimeout = TimeSpan.FromSeconds(30) });
        try
        {
            test(topic);
        }
        finally
        {
            await admin.DeleteTopicsAsync([topic], new DeleteTopicsOptions { RequestTimeout = TimeSpan.FromSeconds(15) });
        }
    }
}
