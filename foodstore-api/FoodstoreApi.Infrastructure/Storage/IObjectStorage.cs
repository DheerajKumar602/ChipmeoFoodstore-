namespace FoodstoreApi.Infrastructure.Storage;

internal interface IObjectStorage
{
    string PublicUrl { get; }

    Task UploadAsync(
        Stream stream,
        string objectName,
        string contentType,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(string objectName, CancellationToken cancellationToken = default);
}
