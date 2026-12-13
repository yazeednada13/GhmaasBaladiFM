using GhmaasBaladi.Domain.Common;

namespace GhmaasBaladi.Domain.Tracks;

/// <summary>
/// Where the right to broadcast a track comes from (the brief requires licensed or royalty-free audio).
/// </summary>
public sealed record TrackLicense
{
    public const int SourceMaxLength = 200;
    public const int UrlMaxLength = 500;

    private TrackLicense(string source, Uri? url)
    {
        Source = source;
        Url = url;
    }

    public string Source { get; }

    public Uri? Url { get; }

    public static Result<TrackLicense> Create(string source, string? url)
    {
        if (string.IsNullOrWhiteSpace(source))
        {
            return TrackErrors.LicenseRequired;
        }

        if (source.Trim().Length > SourceMaxLength)
        {
            return TrackErrors.LicenseTooLong;
        }

        if (string.IsNullOrWhiteSpace(url))
        {
            return new TrackLicense(source.Trim(), null);
        }

        if (url.Length > UrlMaxLength
            || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return TrackErrors.InvalidLicenseUrl;
        }

        return new TrackLicense(source.Trim(), uri);
    }
}
