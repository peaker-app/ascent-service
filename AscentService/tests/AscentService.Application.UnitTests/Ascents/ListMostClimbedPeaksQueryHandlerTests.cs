using AscentService.Application.Abstractions;
using AscentService.Application.Ascents.ListMostClimbedPeaks;
using Common.Application.Pagination;
using Common.Domain.Results;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace AscentService.Application.UnitTests.Ascents;

public sealed class ListMostClimbedPeaksQueryHandlerTests
{
    private readonly IAscentReader _ascentReader = Substitute.For<IAscentReader>();

    private readonly ListMostClimbedPeaksQueryHandler _handler;

    public ListMostClimbedPeaksQueryHandlerTests()
    {
        _ascentReader.ListMostClimbedPeaksAsync(Arg.Any<PageRequest>(), Arg.Any<CancellationToken>())
            .Returns(new PagedResult<MostClimbedPeakResponse>([], 1, 20, 0));

        _handler = new ListMostClimbedPeaksQueryHandler(_ascentReader);
    }

    [Fact]
    public async Task Handle_WithAValidPage_ReadsTheRankingForThatPage()
    {
        PageRequest page = new(2, 20);

        await _handler.Handle(new ListMostClimbedPeaksQuery(page), CancellationToken.None);

        await _ascentReader.Received(1).ListMostClimbedPeaksAsync(page, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WithAPageSizeOverTheLimit_ReturnsSizeOutOfRangeWithoutReading()
    {
        Result<PagedResult<MostClimbedPeakResponse>> result =
            await _handler.Handle(new ListMostClimbedPeaksQuery(new PageRequest(1, 101)), CancellationToken.None);

        result.Error.Should().Be(PaginationErrors.SizeOutOfRange);
        await _ascentReader.DidNotReceive()
            .ListMostClimbedPeaksAsync(Arg.Any<PageRequest>(), Arg.Any<CancellationToken>());
    }
}
