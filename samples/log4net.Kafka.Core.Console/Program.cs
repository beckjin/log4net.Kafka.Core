using log4net;
using log4net.Config;
using System;
using System.IO;

var repository = LogManager.GetRepository(typeof(Program).Assembly);
try
{
    var config = new FileInfo(Path.Combine(AppContext.BaseDirectory, "log4net.config"));
    XmlConfigurator.Configure(repository, config);
    var logger = LogManager.GetLogger(typeof(Program));
    logger.Info("Hello from log4net.Kafka.Core");
    logger.Error("Sample error", new InvalidOperationException("Example exception"));
}
finally
{
    repository.Shutdown();
}
