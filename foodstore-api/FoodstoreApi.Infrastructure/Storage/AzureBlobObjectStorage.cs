using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Configuration;

namespace FoodstoreApi.Infrastructure.Storage;

internal sealed class AzureBlobObjectStorage : IObjectStorage
{
    private readonly BlobContainerClient _containerClient;

    public AzureBlobObjectStorage(IConfiguration configuration)
    {
        var connectionString = configuration["AzureBlob:ConnectionString"]
            ?? throw new InvalidOperationException("AzureBlob:ConnectionString not configured");
        var container = configuration["AzureBlob:Container"] ?? "food-media";

        _containerClient = new BlobContainerClient(connectionString, container);
        var configuredPublicUrl = configuration["AzureBlob:PublicUrl"];
        PublicUrl = (string.IsNullOrWhiteSpace(configuredPublicUrl)
            ? _containerClient.Uri.ToString()
            : configuredPublicUrl).TrimEnd('/');

        try
        {
            _containerClient.CreateIfNotExists(PublicAccessType.None);
        }
        catch (Azure.RequestFailedException)
        {
            // Storage account has allowBlobPublicAccess disabled — container must be pre-created via Portal/CLI.
        }
    }

    public string PublicUrl { get; }

    public async Task UploadAsync(
        Stream stream,
        string objectName,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        var blobClient = _containerClient.GetBlobClient(objectName);
        await blobClient.UploadAsync(
            stream,
            new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders { ContentType = contentType }
            },
            cancellationToken);
    }

    public async Task DeleteAsync(string objectName, CancellationToken cancellationToken = default)
    {
        await _containerClient.DeleteBlobIfExistsAsync(
            objectName,
            DeleteSnapshotsOption.IncludeSnapshots,
            cancellationToken: cancellationToken);
    }
}
