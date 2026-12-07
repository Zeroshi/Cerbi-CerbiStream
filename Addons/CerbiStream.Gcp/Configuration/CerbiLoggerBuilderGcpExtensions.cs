using CerbiClientLogging.Classes.Queues;
using CerbiStream.Storage;
using Google.Cloud.Storage.V1;

namespace CerbiStream.Gcp;

/// <summary>GCP destination extensions for <see cref="CerbiLoggerBuilder"/>.</summary>
public static class CerbiLoggerBuilderGcpExtensions
{
    public static CerbiLoggerBuilder UseGooglePubSub(this CerbiLoggerBuilder builder, string projectId, string topicId)
    {
        return builder.WithQueueSender(new GooglePubSubQueue(projectId, topicId), "GooglePubSub", projectId, topicId);
    }

    public static CerbiLoggerBuilder UseGcs(this CerbiLoggerBuilder builder, StorageClient gcsClient, string bucketName)
    {
        return builder.WithQueueSender(new GcsStorageSender(gcsClient, bucketName), "GCP_GCS", "IAM", bucketName);
    }

    public static CerbiLoggerBuilder UseGcpPlatform(
        this CerbiLoggerBuilder builder,
        string projectId,
        string topicId,
        StorageClient gcsClient,
        string bucketName,
        bool useQueue = true,
        bool useGcs = true)
    {
        if (useQueue)
            builder.UseGooglePubSub(projectId, topicId);
        if (useGcs)
            builder.UseGcs(gcsClient, bucketName);
        return builder;
    }
}
