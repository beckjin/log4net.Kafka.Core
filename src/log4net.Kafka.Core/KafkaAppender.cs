using Confluent.Kafka;
using log4net.Appender;
using log4net.Core;
using System;
using System.Threading;

namespace log4net.Kafka.Core;

/// <summary>
/// 将格式化后的 log4net 日志异步发送到 Kafka。
/// </summary>
public class KafkaAppender : AppenderSkeleton
{
    private const int CloseTimeoutMilliseconds = 5000;
    private IProducer<Null, string> _producer;
    private string _topic;
    private int _deliveryFailed;

    /// <summary>Kafka 连接地址和主题配置。</summary>
    public KafkaSettings KafkaSettings { get; set; }

    /// <inheritdoc />
    protected override bool RequiresLayout => true;

    /// <inheritdoc />
    public override void ActivateOptions()
    {
        lock (LockObj)
        {
            base.ActivateOptions();
            CloseProducer();

            if (string.IsNullOrWhiteSpace(KafkaSettings?.Broker))
            {
                ErrorHandler.Error("KafkaSettings.Broker is required.");
                return;
            }
            if (string.IsNullOrWhiteSpace(KafkaSettings.Topic))
            {
                ErrorHandler.Error("KafkaSettings.Topic is required.");
                return;
            }
            if (Layout == null)
            {
                ErrorHandler.Error("KafkaAppender requires a layout.");
                return;
            }

            try
            {
                var config = new ProducerConfig { BootstrapServers = KafkaSettings.Broker };
                _producer = new ProducerBuilder<Null, string>(config).Build();
                _topic = KafkaSettings.Topic;
            }
            catch (Exception ex)
            {
                ErrorHandler.Error("Could not initialize the Kafka producer.", ex);
            }
        }
    }

    /// <inheritdoc />
    protected override void Append(LoggingEvent loggingEvent)
    {
        // The activation error has already been reported to log4net.
        if (_producer == null)
            return;

        var message = new Message<Null, string> { Value = RenderLoggingEvent(loggingEvent) };
        try
        {
            _producer.Produce(_topic, message, OnDelivery);
        }
        catch (ProduceException<Null, string> ex)
        {
            ReportFailure(_topic, ex.Error);
        }
    }

    private void OnDelivery(DeliveryReport<Null, string> report)
    {
        if (report.Error.IsError)
            ReportFailure(report.Topic, report.Error);
    }

    private void ReportFailure(string topic, Error error)
    {
        // Delivery reports can arrive on a Kafka background thread while Flush holds LockObj.
        Interlocked.Exchange(ref _deliveryFailed, 1);
        ErrorHandler.Error($"Kafka delivery to '{topic}' failed: {error.Reason}");
    }

    /// <inheritdoc />
    public override bool Flush(int millisecondsTimeout)
    {
        lock (LockObj)
        {
            if (_producer == null)
                return true;

            try
            {
                // An empty queue also includes records that the broker rejected.
                var pending = _producer.Flush(TimeSpan.FromMilliseconds(millisecondsTimeout));
                return pending == 0 && Interlocked.Exchange(ref _deliveryFailed, 0) == 0;
            }
            catch (Exception ex)
            {
                ErrorHandler.Error("Could not flush the Kafka producer.", ex);
                return false;
            }
        }
    }

    /// <inheritdoc />
    protected override void OnClose()
    {
        CloseProducer();
        base.OnClose();
    }

    private void CloseProducer()
    {
        if (_producer == null)
            return;

        try
        {
            using var producer = _producer;
            if (producer.Flush(TimeSpan.FromMilliseconds(CloseTimeoutMilliseconds)) != 0)
                ErrorHandler.Error("Kafka producer closed with pending messages.");
        }
        catch (Exception ex)
        {
            ErrorHandler.Error("Could not dispose the Kafka producer.", ex);
        }
        finally
        {
            _producer = null;
            _deliveryFailed = 0;
        }
    }
}
