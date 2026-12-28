# log4net.Kafka.Core

Send log4net events to Apache Kafka. The [NuGet package](https://www.nuget.org/packages/log4net.Kafka.Core/)
includes assemblies for .NET 8 and .NET 10.

```sh
dotnet add package log4net.Kafka.Core --version 2.0.0
```

## Upgrading from 1.x

Version 2.0 drops .NET Standard 2.0. Use a target compatible with `net8.0` or
`net10.0`. If you pin dependencies in your application, update them to at least
`log4net` 3.7.0, `Confluent.Kafka` 2.16.0 and `Newtonsoft.Json` 13.0.4.

The appender and layout type names, XML settings and JSON field names are unchanged.
`log_timestamp` now records the original event time in Unix milliseconds, even
when the layout formats an event later.

## Configure the appender

Save this as `log4net.config` and copy it to the output directory. Set `broker`
to one or more comma-separated bootstrap addresses and `topic` to a writable
Kafka topic. The sample uses a local plaintext broker.

```xml
<?xml version="1.0" encoding="utf-8" ?>
<log4net>
  <appender name="KafkaAppender" type="log4net.Kafka.Core.KafkaAppender, log4net.Kafka.Core">
    <KafkaSettings>
      <broker value="127.0.0.1:9092" />
      <topic value="topic.appname.log" />
    </KafkaSettings>
    <layout type="log4net.Kafka.Core.KafkaLogLayout, log4net.Kafka.Core">
      <appid value="appid" />
    </layout>
  </appender>
  <root>
    <level value="ALL" />
    <appender-ref ref="KafkaAppender" />
  </root>
</log4net>
```

The [console sample](https://github.com/beckjin/log4net.Kafka.Core/tree/master/samples/log4net.Kafka.Core.Console)
loads the configuration and shuts down the repository before the process exits.

```csharp
using log4net;
using log4net.Config;

var repository = LogManager.GetRepository(typeof(Program).Assembly);
try
{
    var config = new FileInfo(Path.Combine(AppContext.BaseDirectory, "log4net.config"));
    XmlConfigurator.Configure(repository, config);
    LogManager.GetLogger(typeof(Program)).Info("Order received");
}
finally
{
    repository.Shutdown();
}
```

`KafkaLogLayout` writes one JSON object per Kafka message. When an exception is
present, `exception` contains `name`, `message` and `stack_trace`.

```json
{
  "log_timestamp": 1735689600000,
  "app_id": "appid",
  "host_name": "orders-01",
  "level": "INFO",
  "logger_name": "Program",
  "message": "Order received",
  "exception": null
}
```

Delivery is asynchronous. Configuration and delivery errors go to the log4net
error handler. Call `KafkaAppender.Flush(millisecondsTimeout)` on the appender
to wait for pending messages. It returns `false` on timeout or a reported
delivery failure. Closing the appender allows up to five seconds for pending
messages before disposing the producer. Messages still pending can be lost.

## Build and test

Use the .NET 10 SDK and install the .NET 8 runtime to run both targets.
Release builds create the NuGet and symbol packages in
`src/log4net.Kafka.Core/bin/Release/`.

```sh
dotnet build -c Release
dotnet test -c Release --no-build
```

Integration tests run when `KAFKA_TEST_BROKER` is set. Use a disposable plaintext
broker that allows topic creation and deletion. The tests create unique topics
and delete them after each run. To run against a local broker and try the sample,
start [Apache Kafka](https://kafka.apache.org/quickstart/) on port 9092, then run

```sh
KAFKA_TEST_BROKER=127.0.0.1:9092 dotnet test -c Release --no-build --max-parallel-test-modules 1
dotnet run --project samples/log4net.Kafka.Core.Console -c Release -f net10.0 --no-build
```

The sample also runs with `-f net8.0`. Create `topic.appname.log` first if your
broker disables automatic topic creation.

## Publishing

Update `Version` in `src/log4net.Kafka.Core/log4net.Kafka.Core.csproj` and merge
to `master`. The [Publish NuGet workflow](https://github.com/beckjin/log4net.Kafka.Core/actions/workflows/publish-nuget.yml)
builds, packs and tests both targets against Kafka. Pull requests only build
and test. A manual run on `master` can retry publication. Existing versions are skipped.

The GitHub environment `nuget` allows only `master` and sets `NUGET_USER` to
the NuGet profile name. The [Trusted Publishing policy](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing)
must match this repository, `publish-nuget.yml` and the `nuget` environment.
Limit it to new versions of `log4net.Kafka.Core`.
