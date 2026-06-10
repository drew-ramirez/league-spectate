using SpectateStreamBot.Core.Models;
using SpectateStreamBot.Core.Ports;
using SpectateStreamBot.Infrastructure.League;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace SpectateStreamBot.Infrastructure.Tests;

public sealed class CameraFollowServiceTests
{
    private static readonly CameraFollowTiming FastTiming = new(
        TimeSpan.Zero,
        TimeSpan.FromMilliseconds(1),
        TimeSpan.FromMilliseconds(5),
        TimeSpan.FromMilliseconds(1));

    [Fact]
    public async Task TryApplyInitialCamera_DoesNotSendKeysWhenWindowIsMissing()
    {
        MockWindowController mock = new(false);
        CameraFollowService service = new(mock, NullLogger<CameraFollowService>.Instance, FastTiming);

        bool applied = await service.TryApplyInitialCameraAsync(CreateParticipant(), new RiotId("FriendName", "NA1"), true, true, CancellationToken.None);

        Assert.False(applied);
        Assert.False(mock.DirectedCameraSent);
        Assert.False(mock.FollowSent);
    }

    [Fact]
    public async Task TryApplyInitialCamera_WithTargetFollow_SendsFollowWithoutDirectedCamera()
    {
        MockWindowController mock = new(true);
        CameraFollowService service = new(mock, NullLogger<CameraFollowService>.Instance, FastTiming);

        bool applied = await service.TryApplyInitialCameraAsync(CreateParticipant(), new RiotId("FriendName", "NA1"), true, true, CancellationToken.None);

        Assert.True(applied);
        Assert.False(mock.DirectedCameraSent);
        Assert.True(mock.FollowSent);
    }

    [Fact]
    public async Task TryApplyInitialCamera_WithoutTargetFollow_SendsDirectedCamera()
    {
        MockWindowController mock = new(true);
        CameraFollowService service = new(mock, NullLogger<CameraFollowService>.Instance, FastTiming);

        bool applied = await service.TryApplyInitialCameraAsync(CreateParticipant(), new RiotId("FriendName", "NA1"), true, false, CancellationToken.None);

        Assert.True(applied);
        Assert.True(mock.DirectedCameraSent);
        Assert.False(mock.FollowSent);
    }

    private static GameParticipant CreateParticipant() =>
        new("puuid", "FriendName", "Lux", 99, 100, 0);

    private sealed class MockWindowController : ISpectatorWindowController
    {
        private readonly bool _focusResult;

        public MockWindowController(bool focusResult)
        {
            _focusResult = focusResult;
        }

        public bool DirectedCameraSent { get; private set; }

        public bool FollowSent { get; private set; }

        public Task<bool> WaitForAndFocusAsync(TimeSpan timeout, CancellationToken cancellationToken) =>
            Task.FromResult(_focusResult);

        public Task EnableDirectedCameraAsync(CancellationToken cancellationToken)
        {
            DirectedCameraSent = true;
            return Task.CompletedTask;
        }

        public Task<bool> FollowParticipantAsync(GameParticipant participant, RiotId? target, CancellationToken cancellationToken)
        {
            FollowSent = true;
            return Task.FromResult(true);
        }
    }
}
