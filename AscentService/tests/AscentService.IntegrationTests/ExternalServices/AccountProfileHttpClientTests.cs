using System.Net;
using AscentService.Domain.Ascents;
using AscentService.Infrastructure.ExternalServices;
using AscentService.IntegrationTests.Fakes;
using Common.Domain.Results;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Polly.CircuitBreaker;
using Xunit;

namespace AscentService.IntegrationTests.ExternalServices;

public sealed class AccountProfileHttpClientTests
{
    private static readonly Guid UserId = Guid.Parse("0198f000-0000-7000-8000-000000000001");

    [Fact]
    public async Task GetExposureAsync_WhenTheProfileAnswers200_ReportsAPublicProfile()
    {
        using StubHttpMessageHandler handler = StubHttpMessageHandler.Responding(HttpStatusCode.OK, "{}");

        Result<OwnerProfileExposure> result = await DirectoryOver(handler).GetExposureAsync(UserId, CancellationToken.None);

        result.Value.Should().Be(OwnerProfileExposure.Public);
    }

    [Fact]
    public async Task GetExposureAsync_WhenTheCardSaysPublic_ReportsAPublicProfile()
    {
        using StubHttpMessageHandler handler =
            StubHttpMessageHandler.Responding(HttpStatusCode.OK, """{"visibility":"Public"}""");

        Result<OwnerProfileExposure> result = await DirectoryOver(handler).GetExposureAsync(UserId, CancellationToken.None);

        result.Value.Should().Be(OwnerProfileExposure.Public);
    }

    [Fact]
    public async Task GetExposureAsync_WhenAClosedProfileAnswers200WithItsCard_ReportsAPrivateProfile()
    {
        using StubHttpMessageHandler handler =
            StubHttpMessageHandler.Responding(HttpStatusCode.OK, """{"visibility":"Private","bio":null}""");

        Result<OwnerProfileExposure> result = await DirectoryOver(handler).GetExposureAsync(UserId, CancellationToken.None);

        result.Value.Should().Be(OwnerProfileExposure.Private);
    }

    [Fact]
    public async Task GetExposureAsync_WhenTheBodyIsNotJson_ReturnsProfileDirectoryUnavailable()
    {
        using StubHttpMessageHandler handler = StubHttpMessageHandler.Responding(HttpStatusCode.OK, "<html>");

        Result<OwnerProfileExposure> result = await DirectoryOver(handler).GetExposureAsync(UserId, CancellationToken.None);

        result.Error.Should().Be(AscentErrors.ProfileDirectoryUnavailable);
    }

    [Fact]
    public async Task GetExposureAsync_WhenTheProfileAnswers404_ReportsANotVisibleProfile()
    {
        using StubHttpMessageHandler handler = StubHttpMessageHandler.Responding(HttpStatusCode.NotFound);

        Result<OwnerProfileExposure> result = await DirectoryOver(handler).GetExposureAsync(UserId, CancellationToken.None);

        result.Value.Should().Be(OwnerProfileExposure.NotVisible);
    }

    [Fact]
    public async Task GetExposureAsync_WhenTheProfileAnswers500_ReturnsProfileDirectoryUnavailable()
    {
        using StubHttpMessageHandler handler =
            StubHttpMessageHandler.Responding(HttpStatusCode.InternalServerError);

        Result<OwnerProfileExposure> result = await DirectoryOver(handler).GetExposureAsync(UserId, CancellationToken.None);

        result.Error.Type.Should().Be(ErrorType.Unavailable);
    }

    [Fact]
    public async Task GetExposureAsync_WhenTheDirectoryIsUnreachable_ReturnsProfileDirectoryUnavailable()
    {
        using StubHttpMessageHandler handler = StubHttpMessageHandler.Failing(new HttpRequestException("down"));

        Result<OwnerProfileExposure> result = await DirectoryOver(handler).GetExposureAsync(UserId, CancellationToken.None);

        result.Error.Should().Be(AscentErrors.ProfileDirectoryUnavailable);
    }

    [Fact]
    public async Task GetExposureAsync_WhenTheDirectoryTimesOut_ReturnsProfileDirectoryUnavailable()
    {
        using StubHttpMessageHandler handler = StubHttpMessageHandler.Failing(new TaskCanceledException("timeout"));

        Result<OwnerProfileExposure> result = await DirectoryOver(handler).GetExposureAsync(UserId, CancellationToken.None);

        result.Error.Type.Should().Be(ErrorType.Unavailable);
    }

    [Fact]
    public async Task GetExposureAsync_WhenTheCircuitIsOpen_ReturnsProfileDirectoryUnavailable()
    {
        using StubHttpMessageHandler handler = StubHttpMessageHandler.Failing(new BrokenCircuitException());

        Result<OwnerProfileExposure> result = await DirectoryOver(handler).GetExposureAsync(UserId, CancellationToken.None);

        result.Error.Should().Be(AscentErrors.ProfileDirectoryUnavailable);
    }

    private static AccountProfileHttpClient DirectoryOver(HttpMessageHandler handler) =>
        new(
            new HttpClient(handler) { BaseAddress = new Uri("http://account-service.test/") },
            NullLogger<AccountProfileHttpClient>.Instance);
}
