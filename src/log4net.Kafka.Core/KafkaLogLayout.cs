using log4net.Core;
using log4net.Layout;
using Newtonsoft.Json;
using System;
using System.IO;
using System.Net;

namespace log4net.Kafka.Core
{
    /// <summary>
    /// Kafka日志模板
    /// </summary>
    public class KafkaLogLayout : LayoutSkeleton
    {
        /// <summary>日志模板已包含异常信息。</summary>
        public KafkaLogLayout() => IgnoresException = false;

        /// <summary>
        /// 应用id（用于日志标识）
        /// </summary>
        public string AppId { get; set; }

        /// <inheritdoc />
        public override void ActivateOptions()
        {
            IgnoresException = false;
        }

        /// <summary>
        /// 日志格式化
        /// </summary>
        /// <param name="writer"></param>
        /// <param name="loggingEvent"></param>
        public override void Format(TextWriter writer, LoggingEvent loggingEvent)
        {
            writer.Write(JsonConvert.SerializeObject(GetKafkaLog(loggingEvent)));
        }

        /// <summary>
        /// LoggingEvent to KafkaLog
        /// </summary>
        /// <param name="loggingEvent"></param>
        /// <returns></returns>
        private KafkaLog GetKafkaLog(LoggingEvent loggingEvent)
        {
            var obj = new KafkaLog
            {
                LogTimestamp = new DateTimeOffset(loggingEvent.TimeStampUtc).ToUnixTimeMilliseconds(),
                AppId = AppId,
                HostName = Dns.GetHostName(),
                Level = loggingEvent.Level.ToString(),
                LoggerName = loggingEvent.LoggerName,
                Message = loggingEvent.RenderedMessage
            };

            if (loggingEvent.ExceptionObject != null)
            {
                obj.Exception = new KafkaLogException
                {
                    Name = loggingEvent.ExceptionObject.GetType().ToString(),
                    Message = loggingEvent.ExceptionObject.Message,
                    StackTrace = loggingEvent.ExceptionObject.StackTrace
                };
            }
            return obj;
        }
    }
}
