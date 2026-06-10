using Microsoft.Extensions.Options;
using SpectateStreamBot.Core.Models;
using SpectateStreamBot.Core.Ports;
using SpectateStreamBot.Infrastructure.Configuration;
using SpectateStreamBot.Infrastructure.League;

namespace SpectateStreamBot.App.Commands;

public sealed class FocusTargetCommand
{
    private readonly IRiotAccountClient _accountClient;
    private readonly IRiotSpectatorClient _spectatorClient;
    private readonly CameraFollowService _cameraFollowService;
    private readonly RiotOptions _riotOptions;
    private readonly LeagueOptions _leagueOptions;

    public FocusTargetCommand(
        IRiotAccountClient accountClient,
        IRiotSpectatorClient spectatorClient,
        CameraFollowService cameraFollowService,
        IOptions<RiotOptions> riotOptions,
        IOptions<LeagueOptions> leagueOptions)
    {
        _accountClient = accountClient;
        _spectatorClient = spectatorClient;
        _cameraFollowService = cameraFollowService;
        _riotOptions = riotOptions.Value;
        _leagueOptions = leagueOptions.Value;
    }

    public async Task<int> ExecuteAsync(string[] args)
    {
        RiotId target = new(_riotOptions.GameName, _riotOptions.TagLine);
        string targetPuuid = await _accountClient.ResolvePuuidAsync(target, CancellationToken.None);
        ActiveGame? activeGame = await _spectatorClient.GetActiveGameAsync(targetPuuid, CancellationToken.None);
        if (activeGame is null)
        {
            Console.WriteLine($"{target} is not in an active spectatable game.");
            return 1;
        }

        GameParticipant? targetParticipant = activeGame.Participants
            .FirstOrDefault(participant => string.Equals(participant.Puuid, targetPuuid, StringComparison.Ordinal));
        if (targetParticipant is null)
        {
            Console.WriteLine($"{target} was not found in the active game participant list.");
            return 1;
        }

        bool applied = await _cameraFollowService.TryApplyInitialCameraAsync(
            targetParticipant,
            target,
            _leagueOptions.PreferDirectedCamera,
            _leagueOptions.TargetFollowEnabled,
            CancellationToken.None);

        Console.WriteLine(applied
            ? $"Camera lock sequence sent for {target}."
            : $"Camera lock sequence was not sent for {target}. Check that the spectator window is open and the roster log has loaded.");
        return applied ? 0 : 1;
    }
}
