using BookmarkImportClient.Web.Services;
using NUnit.Framework;

namespace BookmarkImportClient.Web.Tests
{
    [TestFixture]
    public class BookmarkValidatorTests
    {
        private BookmarkValidator _validator = null!;

        [SetUp]
        public void SetUp()
        {
            _validator = new BookmarkValidator();
        }

        [Test]
        public void Validate_ValidTitleAndHttpsUrl_ReturnsValid()
        {
            var result = _validator.Validate("Example", "https://example.com/article");

            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Errors, Is.Empty);
        }

        [Test]
        public void Validate_ValidTitleAndHttpUrl_ReturnsValid()
        {
            var result = _validator.Validate("Example", "http://example.com");

            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Errors, Is.Empty);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void Validate_MissingTitle_ReturnsTitleError(string? title)
        {
            var result = _validator.Validate(title!, "https://example.com");

            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Errors, Does.Contain("Title is required."));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void Validate_MissingUrl_ReturnsUrlRequiredError(string? url)
        {
            var result = _validator.Validate("Example", url!);

            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Errors, Does.Contain("URL is required."));
        }

        [TestCase("not-a-url")]
        [TestCase("ftp://example.com/file")]
        [TestCase("://missing-scheme")]
        [TestCase("http://")]
        [TestCase("/relative/path")]
        [TestCase("example.com/no-scheme")]
        public void Validate_InvalidUrl_ReturnsUrlFormatError(string url)
        {
            var result = _validator.Validate("Example", url);

            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Errors, Does.Contain("URL must be a valid http:// or https:// URL."));
        }

        [Test]
        public void Validate_MissingTitleAndMissingUrl_ReturnsBothErrors()
        {
            var result = _validator.Validate("", "");

            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Errors, Has.Count.EqualTo(2));
            Assert.That(result.Errors, Does.Contain("Title is required."));
            Assert.That(result.Errors, Does.Contain("URL is required."));
        }

        [Test]
        public void Validate_MissingTitleAndInvalidUrl_ReturnsBothErrors()
        {
            var result = _validator.Validate("   ", "not-a-url");

            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Errors, Has.Count.EqualTo(2));
            Assert.That(result.Errors, Does.Contain("Title is required."));
            Assert.That(result.Errors, Does.Contain("URL must be a valid http:// or https:// URL."));
        }

        [TestCase("https://example.com/path?query=1#fragment")]
        [TestCase("https://sub.example.co.uk/a/b")]
        [TestCase("https://example.com:8080/port")]
        public void Validate_ValidComplexUrls_ReturnsValid(string url)
        {
            var result = _validator.Validate("Example", url);

            Assert.That(result.IsValid, Is.True);
        }

        /// <summary>
        /// Behavior: <see cref="BookmarkValidator.Validate"/> trims the URL before validation
        /// (<c>url.Trim()</c> before <c>Uri.TryCreate</c>).
        /// Assumption: surrounding whitespace is not significant and should not cause
        /// a valid URL to be rejected. If strict no-whitespace behavior is ever required,
        /// this test will need to change along with the validator.
        /// </summary>
        [Test]
        public void Validate_UrlWithSurroundingWhitespace_TrimsAndReturnsValid()
        {
            var result = _validator.Validate("Example", "  https://example.com/article  ");

            Assert.That(result.IsValid, Is.True);
        }

        /// <summary>
        /// Behavior: <see cref="BookmarkValidator.Validate"/> only checks the title with
        /// <c>string.IsNullOrWhiteSpace(title)</c> — it does not trim the title itself.
        /// Assumption: a title with surrounding whitespace is still a valid title and
        /// is stored as-is. If the validator is ever changed to trim/normalize titles,
        /// this test documents the previous behavior and may need updating.
        /// </summary>
        [Test]
        public void Validate_TitleWithSurroundingWhitespace_IsStillValid()
        {
            var result = _validator.Validate("  Example  ", "https://example.com");

            Assert.That(result.IsValid, Is.True);
        }

        [Test]
        public void Validate_UppercaseScheme_ReturnsValid()
        {
            var result = _validator.Validate("Example", "HTTPS://example.com");

            Assert.That(result.IsValid, Is.True);
        }
    }
}
