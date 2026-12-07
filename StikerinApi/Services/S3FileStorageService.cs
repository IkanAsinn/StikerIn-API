using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using StikerinApi.Extensions;
using StikerinApi.Interfaces.Services;
using StikerinApi.Logging;
using StikerinApi.Models.Constants;
using StikerinApi.Models.Options;
using Microsoft.Extensions.Options;

namespace StikerinApi.Services;

/// <summary>
/// SeaweedFS through its S3 API. Two clients are used: the internal one talks to SeaweedFS over the
/// Docker network, the public one only signs URLs with the host phones use (signing needs no network).
/// </summary>
public class S3FileStorageService : IFileStorageService
{
    private readonly IAmazonS3 _internalClient;
    private readonly IAmazonS3 _publicClient;
    private readonly StorageOptions _storageOptions;
    private readonly ILogger<S3FileStorageService> _logger;

    public S3FileStorageService(
        [FromKeyedServices(StorageConstants.InternalClientKey)] IAmazonS3 internalClient,
        [FromKeyedServices(StorageConstants.PublicClientKey)] IAmazonS3 publicClient,
        IOptions<StorageOptions> storageOptions,
        ILogger<S3FileStorageService> logger)
    {
        _internalClient = internalClient;
        _publicClient = publicClient;
        _storageOptions = storageOptions.Value;
        _logger = logger;
    }

    public async Task<string> GetUploadUrlAsync(string objectKey, long sizeBytes, DateTime utcExpiryDate)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(sizeBytes), sizeBytes);

        string url = await CreatePresignedUrlAsync(objectKey, HttpVerb.PUT, utcExpiryDate, sizeBytes);

        methodLog.LogSuccess();

        return url;
    }

    public async Task<string> GetDownloadUrlAsync(string objectKey, DateTime utcExpiryDate)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();

        string url = await CreatePresignedUrlAsync(objectKey, HttpVerb.GET, utcExpiryDate, null);

        methodLog.LogSuccess();

        return url;
    }

    public async Task<long?> GetObjectSizeAsync(string objectKey, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();

        GetObjectMetadataRequest request = new GetObjectMetadataRequest
        {
            BucketName = _storageOptions.BucketName,
            Key = objectKey
        };

        try
        {
            GetObjectMetadataResponse response = await _internalClient.GetObjectMetadataAsync(request, cancellationToken);

            long sizeBytes = response.ContentLength;
            methodLog.LogParameter(nameof(sizeBytes), sizeBytes);
            methodLog.LogSuccess();

            return sizeBytes;
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            // A missing object is an expected answer here, not an error.
            bool isFound = false;
            methodLog.LogParameter(nameof(isFound), isFound);
            methodLog.LogSuccess();

            return null;
        }
    }

    public async Task CopyObjectAsync(string sourceObjectKey, string destinationObjectKey, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();

        CopyObjectRequest request = new CopyObjectRequest
        {
            SourceBucket = _storageOptions.BucketName,
            SourceKey = sourceObjectKey,
            DestinationBucket = _storageOptions.BucketName,
            DestinationKey = destinationObjectKey
        };

        await _internalClient.CopyObjectAsync(request, cancellationToken);

        methodLog.LogSuccess();
    }

    public async Task DeleteObjectAsync(string objectKey, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();

        DeleteObjectRequest request = new DeleteObjectRequest
        {
            BucketName = _storageOptions.BucketName,
            Key = objectKey
        };

        await _internalClient.DeleteObjectAsync(request, cancellationToken);

        methodLog.LogSuccess();
    }

    public async Task<int> DeleteObjectsByPrefixAsync(string prefix, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(prefix), prefix);

        ListObjectsV2Request listRequest = new ListObjectsV2Request
        {
            BucketName = _storageOptions.BucketName,
            Prefix = prefix
        };

        int deletedCount = 0;
        bool hasMorePages = true;

        // Objects are deleted one by one: multi-object delete needs checksum headers that S3-compatible
        // servers handle differently, and one user has few enough objects for this to be fine.
        while (hasMorePages)
        {
            ListObjectsV2Response listResponse = await _internalClient.ListObjectsV2Async(listRequest, cancellationToken);
            List<S3Object> objects = listResponse.S3Objects ?? new List<S3Object>();

            foreach (S3Object storedObject in objects)
            {
                await DeleteObjectAsync(storedObject.Key, cancellationToken);
                deletedCount++;
            }

            hasMorePages = listResponse.IsTruncated == true;
            listRequest.ContinuationToken = listResponse.NextContinuationToken;
        }

        methodLog.LogParameter(nameof(deletedCount), deletedCount);
        methodLog.LogSuccess();

        return deletedCount;
    }

    /// <summary>
    /// With contentLength set, the Content-Length header is part of the signature, so the URL only accepts
    /// a body of exactly that size.
    /// </summary>
    private async Task<string> CreatePresignedUrlAsync(string objectKey, HttpVerb verb, DateTime utcExpiryDate, long? contentLength)
    {
        Uri publicServiceUri = new Uri(_publicClient.Config.ServiceURL);

        // The SDK signs https URLs unless told otherwise; follow the scheme of the configured endpoint.
        Protocol protocol = publicServiceUri.Scheme == Uri.UriSchemeHttp ? Protocol.HTTP : Protocol.HTTPS;

        GetPreSignedUrlRequest request = new GetPreSignedUrlRequest
        {
            BucketName = _storageOptions.BucketName,
            Key = objectKey,
            Verb = verb,
            Expires = utcExpiryDate,
            Protocol = protocol
        };

        if (contentLength is not null)
        {
            request.Headers.ContentLength = contentLength.Value;
        }

        return await _publicClient.GetPreSignedURLAsync(request);
    }
}
