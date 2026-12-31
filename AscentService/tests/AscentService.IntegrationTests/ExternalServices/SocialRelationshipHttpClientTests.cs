using System.Net;
using AscentService.Application.Abstractions;
using AscentService.Domain.Ascents;
using AscentService.Infrastructure.ExternalServices;
using AscentService.IntegrationTests.Fakes;
using Common.Domain.Results;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Polly.CircuitBreaker;
using Xunit;

namespace AscentService.IntegrationTests.ExternalServices;

public sealed class SocialRelationshipHttpClientTests
{
    private static readonly Guid ViewerId = Guid.Parse("0198f000-0000-7000-8000-000000000001");
    private static readonly Guid OwnerId = Guid.Parse("0198f000-0000-7000-8000-000000000002");

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task GetAsync_WhenSocialAnswers_ReturnsTheRelationship(bool follows, bool blocked)
    {
        using StubHttpMessageHandler handler = StubHttpMessageHandler.Responding(
            HttpStatusCode.OK,
            $$"""{"ownerId":"{{OwnerId}}","follows":{{Json(follows)}},"blocked":{{Json(blocked)}}}""");

        Result<OwnerRelationship> result = await DirectoryOver(handler).GetAsync(ViewerId, OwnerId, CancellationToken.None);

        result.Value.Should().Be(new OwnerRelationship(follows, blocked));
    }

    [Fact]
    public async Task GetAsync_WhenSocialAnswers500_ReturnsRelationshipDirectoryUnavailable()
    {
        using StubHttpMessageHandler handler = StubHttpMessageHandler.Responding(HttpStatusCode.InternalServerError);

        Result<OwnerRelationship> result = await DirectoryOver(handler).GetAsync(ViewerId, OwnerId, CancellationToken.None);

        result.Error.Should().Be(AscentErrors.RelationshipDirectoryUnavailable);
    }

    [Fact]
    public async Task GetAsync_WhenTheBodyIsNotJson_ReturnsRelationshipDirectoryUnavailable()
    {
        using StubHttpMessageHandler handler = StubHttpMessageHandler.Responding(HttpStatusCode.OK, "<html>");

        Result<OwnerRelationship> result = await DirectoryOver(handler).GetAsync(ViewerId, OwnerId, CancellationToken.None);

        result.Error.Should().Be(AscentErrors.RelationshipDirectoryUnavailable);
    }

    [Fact]
    public async Task GetAsync_WhenSocialIsUnreachable_ReturnsRelationshipDirectoryUnavailable()
    {
        using StubHttpMessageHandler handler = StubHttpMessageHandler.Failing(new HttpRequestException("down"));

        Result<OwnerRelationship> result = await DirectoryOver(handler).GetAsync(ViewerId, OwnerId, CancellationToken.None);

        result.Error.Type.Should().Be(ErrorType.Unavailable);
    }

    [Fact]
    public async Task GetAsync_WhenSocialTimesOut_ReturnsRelationshipDirectoryUnavailable()
    {
        using StubHttpMessageHandler handler = StubHttpMessageHandler.Failing(new TaskCanceledException("timeout"));

        Result<OwnerRelationship> result = await DirectoryOver(handler).GetAsync(ViewerId, OwnerId, CancellationToken.None);

        result.Error.Should().Be(AscentErrors.RelationshipDirectoryUnavailable);
    }

    [Fact]
    public async Task GetAsync_WhenTheCircuitIsOpen_ReturnsRelationshipDirectoryUnavailable()
    {
        using StubHttpMessageHandler handler = StubHttpMessageHandler.Failing(new BrokenCircuitException());

        Result<OwnerRelationship> result = await DirectoryOver(handler).GetAsync(ViewerId, OwnerId, CancellationToken.None);

        result.Error.Should().Be(AscentErrors.RelationshipDirectoryUnavailable);
    }

    private static string Json(bool value) => value ? "true" : "false";

    private static SocialRelationshipHttpClient DirectoryOver(HttpMessageHandler handler) =>
        new(
            new HttpClient(handler) { BaseAddress = new Uri("http://social-service.test/") },
            NullLogger<SocialRelationshipHttpClient>.Instance);
}
