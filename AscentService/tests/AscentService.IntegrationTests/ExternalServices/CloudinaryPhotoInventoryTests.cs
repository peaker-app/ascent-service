using System.Net;
using System.Text;
using AscentService.Application.Abstractions;
using AscentService.Infrastructure.ExternalServices;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Xunit;

namespace AscentService.IntegrationTests.ExternalServices;

public sealed class CloudinaryPhotoInventoryTests
{
    private const string Folder = "peaker/test/own";

    private static readonly CloudinaryOptions Settings = new()
    {
        CloudName = "test",
        ApiKey = "key",
        ApiSecret = "secret",
        Folder = Folder
    };

    [Fact]
    public async Task ListQuarantinedAsync_WithAssetsOfOtherServices_ReturnsOnlyItsOwn()
    {
        using HttpClient client = new(new CannedHandler(Listing(
            $"{Folder}/mine", "peaker/test/other/theirs", $"{Folder}-legacy/lookalike")));

        IReadOnlyCollection<StoredAsset> assets =
            await InventoryOver(client).ListQuarantinedAsync(CancellationToken.None);

        assets.Select(asset => asset.PublicId).Should().Equal($"{Folder}/mine");
    }

    private static CloudinaryPhotoInventory InventoryOver(HttpClient client)
    {
        CloudinaryFactory factory = new(Options.Create(Settings));
        factory.Client.Api.Client = client;

        return new CloudinaryPhotoInventory(factory);
    }

    private static string Listing(params string[] publicIds) =>
        $$"""{"resources":[{{string.Join(",", publicIds.Select(Resource))}}]}""";

    private static string Resource(string publicId) =>
        $$"""{"public_id":"{{publicId}}","type":"authenticated","created_at":"2026-01-01T00:00:00Z"}""";

    private sealed class CannedHandler(string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
    }
}
