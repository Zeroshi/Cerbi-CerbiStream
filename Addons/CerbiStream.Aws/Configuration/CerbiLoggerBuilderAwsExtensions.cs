using Amazon.S3;
using CerbiClientLogging.Classes.Queues;
using CerbiStream.Storage;

namespace CerbiStream.Aws;

/// <summary>AWS destination extensions for <see cref="CerbiLoggerBuilder"/>.</summary>
public static class CerbiLoggerBuilderAwsExtensions
{
    public static CerbiLoggerBuilder UseAwsSqs(this CerbiLoggerBuilder builder, string accessKey, string secretKey, string region, string queueUrl)
    {
        return builder.WithQueueSender(new AwsSqsQueue(accessKey, secretKey, region, queueUrl), "AWS_SQS", region, queueUrl);
    }

    public static CerbiLoggerBuilder UseAwsKinesis(this CerbiLoggerBuilder builder, string accessKey, string secretKey, string region, string streamName)
    {
        return builder.WithQueueSender(new AWSKinesisStream(accessKey, secretKey, region, streamName), "AWS_Kinesis", region, streamName);
    }

    public static CerbiLoggerBuilder UseS3(this CerbiLoggerBuilder builder, IAmazonS3 s3Client, string bucketName)
    {
        return builder.WithQueueSender(new S3StorageSender(s3Client, bucketName), "AWS_S3", "IAM", bucketName);
    }

    public static CerbiLoggerBuilder UseAwsPlatform(
        this CerbiLoggerBuilder builder,
        string accessKey,
        string secretKey,
        string region,
        string queueUrl,
        IAmazonS3 s3Client,
        string bucketName,
        bool useQueue = true,
        bool useS3 = true)
    {
        if (useQueue)
            builder.UseAwsSqs(accessKey, secretKey, region, queueUrl);
        if (useS3)
            builder.UseS3(s3Client, bucketName);
        return builder;
    }
}
