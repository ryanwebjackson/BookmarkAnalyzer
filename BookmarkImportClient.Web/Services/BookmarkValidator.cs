using System;
using System.Collections.Generic;

namespace BookmarkImportClient.Web.Services
{
    public sealed class BookmarkValidator
    {
        public BookmarkValidationResult Validate(string? title, string? url)
        {
            var errors = new List<string>();

            if (string.IsNullOrWhiteSpace(title))
                errors.Add("Title is required.");

            if (string.IsNullOrWhiteSpace(url))
            {
                errors.Add("URL is required.");
            }
            else if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
                     || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                errors.Add("URL must be a valid http:// or https:// URL.");
            }

            return new BookmarkValidationResult(errors);
        }
    }

    public sealed class BookmarkValidationResult
    {
        public BookmarkValidationResult(IReadOnlyList<string> errors)
        {
            Errors = errors;
        }

        public IReadOnlyList<string> Errors { get; }
        public bool IsValid => Errors.Count == 0;
    }
}
