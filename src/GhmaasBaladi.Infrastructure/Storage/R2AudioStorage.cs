using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using GhmaasBaladi.Application.Abstractions;

namespace GhmaasBaladi.Infrastructure.Storage;

public sealed class R2StorageOptions
{
    public string? AccountId { get; set; }

    public string? AccessKeyId { get; set; }

    public string? SecretAccessKey { get; set; }

    public string? Bucket { get; set; }

    /// <summary>Public base URL players download from, e.g. <c>https://pub-xxxx.r2.dev</c> or a custom domain.</summary>
    public string? PublicBaseUrl { get; set; }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(AccountId) && !string.IsNullOrWhiteSpace(AccessKeyId)
        && !string.IsNullOrWhiteSpace(SecretAccessKey) && !string.IsNullOrWhiteSpace(Bucket)
        && Uri.TryCreate(PublicBaseUrl, UriKind.Absolute, out _);
}

/// <summary>
/// Cloudflare R2 through its S3-compatible API. Only uploads, deletes and checks go through the server; players
/// download straight from the public bucket URL, so audio never uses the app host's bandwidth.
/// </summary>
public sealed class R2AudioStorage : IAudioStorage, IDisposable
{
    private readonly AmazonS3Client _client;
    private readonly string _bucket;
    private readonly string _publicBase;

    public R2AudioStorage(R2StorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!options.IsConfigured)
        {
            throw new ArgumentException("R2 storage is not fully configured.", nameof(options));
        }

        _bucket = options.Bucket!;
        _publicBase = options.PublicBaseUrl!.TrimEnd('/');
        _client = new AmazonS3Client(
            new BasicAWSCredentials(options.AccessKeyId, options.SecretAccessKey),
            new AmazonS3Config
            {
                ServiceURL = $"https://{options.AccountId}.r2.cloudflarestorage.com",
                AuthenticationRegion = "auto",
                ForcePathStyle = true,
                // R2 does not support the SDK's newer default integrity checksums on every operation.
                RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
                ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
            });
    }

    public string Name => "r2";

    public Uri GetPublicUrl(string storageKey) =>
        new($"{_publicBase}/{Uri.EscapeDataString(storageKey).Replace("%2F", "/", StringComparison.Ordinal)}");

    public async Task UploadAsync(string storageKey, Stream content, string contentType, CancellationToken cancellationToken)
    {
        var request = new PutObjectRequest
        {
            BucketName = _bucket,
            Key = storageKey,
            InputStream = content,
            ContentType = contentType,
            AutoCloseStream = false,
            DisablePayloadSigning = true,
        };
        // Keys are never reused, so the file can be cached forever by browsers and Cloudflare's edge.
        request.Headers.CacheControl = "public, max-age=31536000, immutable";
        await _client.PutObjectAsync(request, cancellationToken);
    }

    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken) =>
        _client.DeleteObjectAsync(_bucket, storageKey, cancellationToken);

    public async Task<bool> ExistsAsync(string storageKey, CancellationToken cancellationToken)
    {
        try
        {
            await _client.GetObjectMetadataAsync(_bucket, storageKey, cancellationToken);
            return true;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    public async Task<bool> IsReachableAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _client.ListObjectsV2Async(new ListObjectsV2Request { BucketName = _bucket, MaxKeys = 1 }, cancellationToken);
            return true;
        }
        catch (AmazonServiceException)
        {
            return false;
        }
    }

    public void Dispose() => _client.Dispose();
}
