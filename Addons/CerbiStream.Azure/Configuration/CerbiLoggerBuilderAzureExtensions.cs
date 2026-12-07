using CerbiClientLogging.Classes.Queues;

namespace CerbiStream.Azure;

/// <summary>Azure destination extensions for <see cref="CerbiLoggerBuilder"/>.</summary>
public static class CerbiLoggerBuilderAzureExtensions
{
    public static CerbiLoggerBuilder UseAzureServiceBus(this CerbiLoggerBuilder builder, string connectionString, string queueName)
    {
        return builder.WithQueueSender(new AzureServiceBusQueue(connectionString, queueName), "AzureServiceBus", connectionString, queueName);
    }

    public static CerbiLoggerBuilder UseAzureQueue(this CerbiLoggerBuilder builder, string connectionString, string queueName)
    {
        return builder.WithQueueSender(new AzureQueues(connectionString, queueName), "AzureQueue", connectionString, queueName);
    }

    public static CerbiLoggerBuilder UseBlobStorage(this CerbiLoggerBuilder builder, string connectionString, string containerName)
    {
        return builder.WithQueueSender(new BlobStorageSender(connectionString, containerName), "AzureBlob", connectionString, containerName);
    }

    public static CerbiLoggerBuilder UseAzurePlatform(
        this CerbiLoggerBuilder builder,
        string queueConnectionString,
        string queueName,
        string blobConnectionString,
        string blobContainer,
        bool useQueue = true,
        bool useBlob = true)
    {
        if (useQueue)
            builder.UseAzureServiceBus(queueConnectionString, queueName);
        if (useBlob)
            builder.UseBlobStorage(blobConnectionString, blobContainer);
        return builder;
    }
}
