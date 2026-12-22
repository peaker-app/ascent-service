using AscentService.Application.Ascents.ReplayAllAscents;
using AscentService.Application.UnitTests.TestData;
using AscentService.Domain.Ascents;
using Common.Application.Abstractions;
using Common.Domain.Results;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace AscentService.Application.UnitTests.Ascents;

public sealed class ReplayAllAscentsCommandHandlerTests
{
    private readonly IAscentRepository _ascentRepository = Substitute.For<IAscentRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private readonly ReplayAllAscentsCommandHandler _handler;

    public ReplayAllAscentsCommandHandlerTests() =>
        _handler = new ReplayAllAscentsCommandHandler(_ascentRepository, _unitOfWork);

    [Fact]
    public async Task Handle_AcrossSeveralBatches_RepublishesEveryAscentAndSavesPerBatch()
    {
        Ascent[] first = [AscentFactory.Registered(), AscentFactory.Registered()];
        Ascent[] second = [AscentFactory.Registered()];
        _ascentRepository.GetBatchAfterAsync(null, 2, Arg.Any<CancellationToken>()).Returns(first);
        _ascentRepository.GetBatchAfterAsync(first[^1].Id, 2, Arg.Any<CancellationToken>()).Returns(second);

        Result<AscentReplayAllResponse> result =
            await _handler.Handle(new ReplayAllAscentsCommand(2), CancellationToken.None);

        result.Value.AscentsRepublished.Should().Be(3);
        await _unitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WithoutAscents_SavesNothing()
    {
        _ascentRepository.GetBatchAfterAsync(null, 500, Arg.Any<CancellationToken>()).Returns([]);

        Result<AscentReplayAllResponse> result =
            await _handler.Handle(new ReplayAllAscentsCommand(500), CancellationToken.None);

        result.Value.AscentsRepublished.Should().Be(0);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ExactlyAFullBatch_AsksForTheNextOneAndStopsWhenEmpty()
    {
        Ascent[] full = [AscentFactory.Registered()];
        _ascentRepository.GetBatchAfterAsync(null, 1, Arg.Any<CancellationToken>()).Returns(full);
        _ascentRepository.GetBatchAfterAsync(full[0].Id, 1, Arg.Any<CancellationToken>()).Returns([]);

        Result<AscentReplayAllResponse> result =
            await _handler.Handle(new ReplayAllAscentsCommand(1), CancellationToken.None);

        result.Value.AscentsRepublished.Should().Be(1);
    }
}
