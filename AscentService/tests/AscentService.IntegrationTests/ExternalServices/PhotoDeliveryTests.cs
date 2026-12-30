using AscentService.Infrastructure.ExternalServices;
using FluentAssertions;
using Xunit;

namespace AscentService.IntegrationTests.ExternalServices;

public sealed class PhotoDeliveryTests
{
    [Fact]
    public void Sanitizing_StripsTheColourProfile() =>
        PhotoDelivery.Sanitizing().ToString().Should().Contain("strip_profile");

    [Fact]
    public void Sanitizing_UsesOnlyFlagsCloudinaryAccepts() =>
        PhotoDelivery.Sanitizing().ToString().Should().NotContain("strip_exif");

    [Fact]
    public void StoredFormat_ForcesARecodeSoTheStoredBytesAreNeverTheUploadedOnes() =>
        PhotoDelivery.StoredFormat.Should().Be("webp");

    [Theory]
    [InlineData("", true)]
    [InlineData("00112233445566778899aabbccddeeff", true)]
    [InlineData("not-a-hex-key", false)]
    [InlineData("abc", false)]
    public void CloudinaryOptions_AcceptOnlyAnEmptyOrHexAuthTokenKey(string key, bool expected) =>
        new CloudinaryOptions { AuthTokenKey = key }.HasValidAuthTokenKey.Should().Be(expected);
}
