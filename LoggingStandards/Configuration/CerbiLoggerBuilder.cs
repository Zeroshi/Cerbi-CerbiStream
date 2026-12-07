using CerbiClientLogging.Classes;
using CerbiClientLogging.Classes.Queues;
using CerbiClientLogging.Implementations;
using CerbiClientLogging.Interfaces;
using CerbiClientLogging.Interfaces.SendMessage;
using CerbiStream.Logging.Configuration;
using System;
using System.Collections.Generic;

/// <summary>
/// Fluent builder for the legacy queue-backed <see cref="Logging"/> helper.
/// Cloud destinations live in add-on packages (CerbiStream.Aws, CerbiStream.Azure, …);
/// call those packages' <c>Use*</c> extension methods, which use <see cref="WithQueueSender"/>.
/// </summary>
public class CerbiLoggerBuilder
{
    private ISendMessage? _queue;
    private bool _encryptionEnabled = true;
    private bool _debugMode = false;

    private CerbiStreamOptions _options = new CerbiStreamOptions();

    /// <summary>
    /// Sets the queue/storage sender used by <see cref="Build"/>. Prefer add-on extension methods
    /// such as <c>UseAwsSqs</c> / <c>UseAzureServiceBus</c> which call this helper.
    /// </summary>
    public CerbiLoggerBuilder WithQueueSender(ISendMessage sender, string queueType, string host, string name)
    {
        _queue = sender ?? throw new ArgumentNullException(nameof(sender));
        _options.WithQueue(queueType, host, name);
        return this;
    }

    /// <summary>HTTP endpoint sender (stays in core — no cloud SDK).</summary>
    public CerbiLoggerBuilder UseHttp(string endpoint, Dictionary<string, string>? headers = null)
    {
        _queue = new HttpMessageSender(endpoint, headers);
        _options.WithQueue("HttpEndpoint", endpoint, "HttpMessage");
        return this;
    }

    /// <summary>Kafka CLI stub (stays in core — no Confluent/cloud SDK package reference).</summary>
    public CerbiLoggerBuilder UseKafka(string bootstrapServers, string topic)
    {
        _queue = new KafkaStream(bootstrapServers, topic);
        _options.WithQueue("Kafka", bootstrapServers, topic);
        return this;
    }

    public CerbiLoggerBuilder EnableEncryption(bool enable = true)
    {
        _encryptionEnabled = enable;
        return this;
    }

    public CerbiLoggerBuilder EnableDebugMode(bool enable = true)
    {
        _debugMode = enable;
        return this;
    }

    public CerbiLoggerBuilder WithOptions(Action<CerbiStreamOptions> configure)
    {
        configure(_options);
        return this;
    }

    public Logging Build(ConvertToJson jsonConverter, IEncryption encryption)
    {
        if (_queue == null)
            throw new InvalidOperationException("A queue must be selected before building the logger.");
        return new Logging(_queue, jsonConverter, encryption, _options);
    }
}
