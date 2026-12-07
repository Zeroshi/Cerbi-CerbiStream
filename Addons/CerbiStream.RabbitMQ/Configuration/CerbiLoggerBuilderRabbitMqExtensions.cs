using CerberClientLogging.Classes.Queues;

namespace CerbiStream.RabbitMQ;

/// <summary>RabbitMQ destination extensions for <see cref="CerbiLoggerBuilder"/>.</summary>
public static class CerbiLoggerBuilderRabbitMqExtensions
{
    public static CerbiLoggerBuilder UseRabbitMQ(this CerbiLoggerBuilder builder, string host, string queueName)
    {
        return builder.WithQueueSender(new RabbitMessageQueue(host, queueName), "RabbitMQ", host, queueName);
    }
}
