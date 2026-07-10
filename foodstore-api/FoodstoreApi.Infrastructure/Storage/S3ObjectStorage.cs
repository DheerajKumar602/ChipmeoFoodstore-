using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Util;
using Microsoft.Extensions.Configuration;

namespace FoodstoreApi.Infrastructure.Storage;

internal sealed class S3ObjectStorage : IObjectStorage, IDisposable
{
    private readonly IAmazonS3 _client;
    private readonly string _bucket;

    public S3ObjectStorage(IConfiguration configuration)
    {
        var endpoint = configuration["S3:Endpoint"] ?? "http://rustfs:9000";
        if (!endpoint.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            && !endpoint.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            endpoint = $"http://{endpoint}";
        }

        _bucket = configuration["S3:Bucket"] ?? "food-media";
        PublicUrl = (configuration["S3:PublicUrl"] ?? $"{endpoint.TrimEnd('/')}/{_bucket}").TrimEnd('/');

        var clientConfig = new AmazonS3Config
        {
            ServiceURL = endpoint,
            ForcePathStyle = true
        };
        var credentials = new BasicAWSCredentials(
            configuration["S3:AccessKey"]
                ?? throw new InvalidOperationException("S3:AccessKey not configured"),
            configuration["S3:SecretKey"]
                ?? throw new InvalidOperationException("S3:SecretKey not configured"));

        _client = new AmazonS3Client(credentials, clientConfig);
    }

    public string PublicUrl { get; }

    public async Task UploadAsync(
        Stream stream,
        string objectName,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        await EnsureBucketExistsAsync();

        var request = new PutObjectRequest
        {
            BucketName = _bucket,
            Key = objectName,
            InputStream = stream,
            ContentType = contentType
        };
        if (stream.CanSeek)
        {
            request.Headers.ContentLength = stream.Length;
        }

        await _client.PutObjectAsync(request, cancellationToken);
    }

    public async Task DeleteAsync(string objectName, CancellationToken cancellationToken = default)
    {
        await _client.DeleteObjectAsync(
            new DeleteObjectRequest { BucketName = _bucket, Key = objectName },
            cancellationToken);
    }

    public void Dispose()
    {
        _client.Dispose();
    }

    private async Task EnsureBucketExistsAsync()
    {
        if (!await AmazonS3Util.DoesS3BucketExistV2Async(_client, _bucket))
        {
            await _client.PutBucketAsync(new PutBucketRequest { BucketName = _bucket });
        }

        await _client.PutBucketPolicyAsync(new PutBucketPolicyRequest
        {
            BucketName = _bucket,
            Policy = $$"""
            {
              "Version": "2012-10-17",
              "Statement": [
                {
                  "Effect": "Allow",
                  "Principal": "*",
                  "Action": "s3:GetObject",
                  "Resource": "arn:aws:s3:::{{_bucket}}/*"
                }
              ]
            }
            """
        });
    }
}
