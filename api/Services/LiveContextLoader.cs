namespace WebApi.Services;

using WebApi.Entities;
using WebApi.Helpers;
using WebApi.Repositories;

internal interface ILiveContextLoader
{
    Task<LiveContext> Load(int id);
}

internal class LiveContextLoader : ILiveContextLoader
{
    private readonly IMatchRepository _matchRepository;
    private readonly ITeamRepository _teamRepository;
    private readonly IPlayerRepository _playerRepository;

    public LiveContextLoader(
        IMatchRepository matchRepository,
        ITeamRepository teamRepository,
        IPlayerRepository playerRepository)
    {
        _matchRepository = matchRepository;
        _teamRepository = teamRepository;
        _playerRepository = playerRepository;
    }

    public async Task<LiveContext> Load(int id)
    {
        var match = await _matchRepository.GetById(id);

        if (match == null)
            throw new KeyNotFoundException("match not found");

        var selections = (await _matchRepository.GetSelections(id)).Where(selection => selection.IsPlayingXi).ToList();
        var innings = (await _matchRepository.GetInnings(id)).ToList();
        var teamIds = new[] { match.HomeTeamId, match.AwayTeamId }.Where(teamId => teamId.HasValue).Select(teamId => teamId!.Value).ToHashSet();
        foreach (var inningsEntry in innings)
        {
            teamIds.Add(inningsEntry.BattingTeamId);
            teamIds.Add(inningsEntry.BowlingTeamId);
        }

        var teamsById = await _teamRepository.GetByIds(teamIds);

        var playerIds = selections.Select(selection => selection.PlayerId).ToHashSet();
        foreach (var inningsEntry in innings)
        {
            if (inningsEntry.OpeningStrikerPlayerId.HasValue) playerIds.Add(inningsEntry.OpeningStrikerPlayerId.Value);
            if (inningsEntry.OpeningNonStrikerPlayerId.HasValue) playerIds.Add(inningsEntry.OpeningNonStrikerPlayerId.Value);
        }

        var deliveriesByInnings = new Dictionary<int, List<BallDelivery>>();
        foreach (var inningsEntry in innings)
        {
            var deliveries = (await _matchRepository.GetDeliveries(inningsEntry.InningsId)).ToList();
            deliveriesByInnings[inningsEntry.InningsId] = deliveries;

            foreach (var delivery in deliveries)
            {
                playerIds.Add(delivery.BatsmanId);
                playerIds.Add(delivery.BowlerId);
                if (delivery.DismissedBatsmanId.HasValue) playerIds.Add(delivery.DismissedBatsmanId.Value);
                if (delivery.IncomingBatterId.HasValue) playerIds.Add(delivery.IncomingBatterId.Value);
                if (delivery.FielderId.HasValue) playerIds.Add(delivery.FielderId.Value);
                if (delivery.SecondFielderId.HasValue) playerIds.Add(delivery.SecondFielderId.Value);
            }
        }

        var playersById = await _playerRepository.GetByIds(playerIds);

        return new LiveContext(match, selections, innings, deliveriesByInnings, teamsById, playersById);
    }
}
