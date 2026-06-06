namespace WebApi.Services;

using AutoMapper;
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
    Task<LiveScoreResponse> UndoLastDelivery(int id);
    Task Delete(int id);
    Task DeleteAll();
}

public class MatchService : IMatchService
{
    private readonly IMatchRepository _matchRepository;
    private readonly IMapper _mapper;
    private readonly IMatchSetupService _matchSetupService;
    private readonly ICricsheetService _cricsheetService;
    private readonly ILiveScoringService _liveScoringService;

    public MatchService(
        IMatchRepository matchRepository,
        IMapper mapper,
        IMatchSetupService matchSetupService,
        ICricsheetService cricsheetService,
        ILiveScoringService liveScoringService)
    {
        _matchRepository = matchRepository;
        _mapper = mapper;
        _matchSetupService = matchSetupService;
        _cricsheetService = cricsheetService;
        _liveScoringService = liveScoringService;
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
        var match = _mapper.Map<Match>(model);
        match.Status ??= "Draft";

        return await _matchRepository.Create(match);
    }

    public async Task Update(int id, UpdateRequest model)
    {
        var match = await _matchRepository.GetById(id);

        if (match == null)
            throw new KeyNotFoundException("match not found");

        _mapper.Map(model, match);

        await _matchRepository.Update(match);
    }

    public async Task<SetupResponse> GetSetup(int id)
    {
        return await _matchSetupService.GetSetup(id);
    }

    public async Task<SetupResponse> CreateSetup(SetupRequest model)
    {
        return await _matchSetupService.CreateSetup(model);
    }

    public async Task<SetupResponse> UpdateSetup(int id, SetupRequest model)
    {
        return await _matchSetupService.UpdateSetup(id, model);
    }

    public async Task<CricsheetMatchDocument> GetCricsheet(int id)
    {
        return await _cricsheetService.GetCricsheet(id);
    }

    public async Task<int> CreateCricsheet(CricsheetMatchDocument model)
    {
        return await _cricsheetService.CreateCricsheet(model);
    }

    public async Task<CricsheetMatchDocument> UpdateCricsheet(int id, CricsheetMatchDocument model)
    {
        return await _cricsheetService.UpdateCricsheet(id, model);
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
        return await _liveScoringService.StartInnings(id, model);
    }

    public async Task<LiveScoreResponse> RecordDelivery(int id, RecordDeliveryRequest model)
    {
        return await _liveScoringService.RecordDelivery(id, model);
    }

    public async Task<LiveScoreResponse> UpdateStriker(int id, UpdateStrikerRequest model)
    {
        return await _liveScoringService.UpdateStriker(id, model);
    }

    public async Task<LiveScoreResponse> UpdateMatchControl(int id, MatchControlRequest model)
    {
        return await _liveScoringService.UpdateMatchControl(id, model);
    }

    public async Task<LiveScoreResponse> UndoLastDelivery(int id)
    {
        return await _liveScoringService.UndoLastDelivery(id);
    }

    public async Task Delete(int id)
    {
        await _matchRepository.Delete(id);
    }

    public async Task DeleteAll()
    {
        await _matchRepository.DeleteAll();
    }
}
