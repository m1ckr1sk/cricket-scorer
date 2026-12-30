namespace WebApi.Services;

using WebApi.Helpers;
using WebApi.Entities;
using WebApi.Models.Matches;
using WebApi.Repositories;

public interface IMatchService
{
    Task<IEnumerable<Match>> GetAll();
    Task<Match> GetById(int id);
    Task<int> Create(CreateRequest model);
    Task Update(int id, UpdateRequest model);
    Task<SetupResponse> GetSetup(int id);
    Task<SetupResponse> CreateSetup(SetupRequest model);
    Task<SetupResponse> UpdateSetup(int id, SetupRequest model);
    Task<CricsheetMatchDocument> GetCricsheet(int id);
    Task<int> CreateCricsheet(CricsheetMatchDocument model);
    Task<CricsheetMatchDocument> UpdateCricsheet(int id, CricsheetMatchDocument model);
    Task<LiveScoreResponse> GetLive(int id);
    Task<MatchSummaryResponse> GetSummary(int id);
    Task<LiveScoreResponse> StartInnings(int id, StartLiveInningsRequest model);
    Task<LiveScoreResponse> RecordDelivery(int id, RecordDeliveryRequest model);
    Task<LiveScoreResponse> UpdateStriker(int id, UpdateStrikerRequest model);
    Task<LiveScoreResponse> UpdateMatchControl(int id, MatchControlRequest model);
    Task<LiveScoreResponse> UndoLastDelivery(int id, UndoRequest? model);
    Task Delete(int id);
    Task DeleteAll();
}

public class MatchService : IMatchService
{
    private readonly IMatchRepository _matchRepository;
    private readonly ITeamRepository _teamRepository;
    private readonly IMatchSetupService _matchSetupService;
    private readonly ICricsheetImportService _cricsheetImportService;
    private readonly ICricsheetExportService _cricsheetExportService;
    private readonly ILiveScoringService _liveScoringService;
    private readonly IMatchStatusService _matchStatusService;

    public MatchService(
        IMatchRepository matchRepository,
        ITeamRepository teamRepository,
        IMatchSetupService matchSetupService,
        ICricsheetImportService cricsheetImportService,
        ICricsheetExportService cricsheetExportService,
        ILiveScoringService liveScoringService,
        IMatchStatusService matchStatusService)
    {
        _matchRepository = matchRepository;
        _teamRepository = teamRepository;
        _matchSetupService = matchSetupService;
        _cricsheetImportService = cricsheetImportService;
        _cricsheetExportService = cricsheetExportService;
        _liveScoringService = liveScoringService;
        _matchStatusService = matchStatusService;
    }

    public async Task<IEnumerable<Match>> GetAll()
    {
        return await _matchRepository.GetAll();
    }

    public async Task<Match> GetById(int id)
    {
        var match = await _matchRepository.GetById(id);

        if (match == null)
            throw new KeyNotFoundException("match not found");

        return match;
    }

    public async Task<int> Create(CreateRequest model)
    {
        await EnsureTeamsExist(model.HomeTeamId, model.AwayTeamId, model.TossWinnerTeamId);

        var match = model.ToMatch();
        match.Status ??= MatchStatus.Draft;

        return await _matchRepository.Create(match);
    }

    public Task Update(int id, UpdateRequest model)
    {
        return _matchRepository.WithLock(id, async () =>
        {
            await ApplyUpdate(id, model);
            return true;
        });
    }

    private async Task ApplyUpdate(int id, UpdateRequest model)
    {
        var match = await _matchRepository.GetById(id);

        if (match == null)
            throw new KeyNotFoundException("match not found");

        if (!string.IsNullOrEmpty(model.Status) && model.Status != match.Status)
            throw new AppException("the status cannot be changed here; it follows the match setup and scoring");

        await EnsureTeamsExist(model.HomeTeamId, model.AwayTeamId, model.TossWinnerTeamId);

        var isScoredHere = (await _matchRepository.GetInnings(id)).Any();
        var isLocked = LockedSetup.AppliesTo(match, isScoredHere);
        var locked = LockedSetup.From(match);

        model.ApplyTo(match);

        if (isLocked)
            locked.EnsureUnchanged(match);
        else
            match.Status = _matchStatusService.DetermineStatus(match, await _matchRepository.GetSelections(id));

        await _matchRepository.Update(match);
    }

    public async Task<SetupResponse> GetSetup(int id)
    {
        return await _matchSetupService.GetSetup(id);
    }

    public async Task<SetupResponse> CreateSetup(SetupRequest model)
    {
        return await DbTransaction.Run(() => _matchSetupService.CreateSetup(model));
    }

    public async Task<SetupResponse> UpdateSetup(int id, SetupRequest model)
    {
        return await _matchRepository.WithLock(id, () => _matchSetupService.UpdateSetup(id, model));
    }

    public async Task<CricsheetMatchDocument> GetCricsheet(int id)
    {
        return await _cricsheetExportService.GetCricsheet(id);
    }

    public async Task<int> CreateCricsheet(CricsheetMatchDocument model)
    {
        return await DbTransaction.Run(() => _cricsheetImportService.CreateCricsheet(model));
    }

    public async Task<CricsheetMatchDocument> UpdateCricsheet(int id, CricsheetMatchDocument model)
    {
        return await _matchRepository.WithLock(id, () => _cricsheetImportService.UpdateCricsheet(id, model));
    }

    public async Task<LiveScoreResponse> GetLive(int id)
    {
        return await _liveScoringService.GetLive(id);
    }

    public async Task<MatchSummaryResponse> GetSummary(int id)
    {
        return await _liveScoringService.GetSummary(id);
    }

    public async Task<LiveScoreResponse> StartInnings(int id, StartLiveInningsRequest model)
    {
        return await _matchRepository.WithLock(id, () => _liveScoringService.StartInnings(id, model));
    }

    public async Task<LiveScoreResponse> RecordDelivery(int id, RecordDeliveryRequest model)
    {
        return await _matchRepository.WithLock(id, () => _liveScoringService.RecordDelivery(id, model));
    }

    public async Task<LiveScoreResponse> UpdateStriker(int id, UpdateStrikerRequest model)
    {
        return await _matchRepository.WithLock(id, () => _liveScoringService.UpdateStriker(id, model));
    }

    public async Task<LiveScoreResponse> UpdateMatchControl(int id, MatchControlRequest model)
    {
        return await _matchRepository.WithLock(id, () => _liveScoringService.UpdateMatchControl(id, model));
    }

    public async Task<LiveScoreResponse> UndoLastDelivery(int id, UndoRequest? model)
    {
        return await _matchRepository.WithLock(id, () => _liveScoringService.UndoLastDelivery(id, model));
    }

    public async Task Delete(int id)
    {
        await _matchRepository.WithLock(id, async () =>
        {
            await GetById(id);
            await _matchRepository.Delete(id);
            return true;
        });
    }

    public async Task DeleteAll()
    {
        await _matchRepository.DeleteAll();
    }

    private async Task EnsureTeamsExist(params int?[] teamIds)
    {
        var ids = teamIds.OfType<int>().Distinct().ToList();
        if (ids.Count == 0)
            return;

        var teams = await _teamRepository.GetByIds(ids);
        foreach (var id in ids.Where(id => !teams.ContainsKey(id)))
            throw new AppException("team {0} not found", id);
    }
}
