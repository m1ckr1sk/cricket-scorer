namespace WebApi.Services;

using AutoMapper;
using BCrypt.Net;
using WebApi.Entities;
using WebApi.Helpers;
using WebApi.Models.Matches;
using WebApi.Repositories;

public interface IMatchService
{
    Task<IEnumerable<Match>> GetAll();
    Task<Match> GetById(int id);
    Task<int> Create(CreateRequest model);
    Task Update(int id, UpdateRequest model);
    Task Delete(int id);
    Task DeleteAll();
}

public class MatchService : IMatchService
{
    private IMatchRepository _matchRepository;
    private readonly IMapper _mapper;

    public MatchService(
        IMatchRepository matchRepository,
        IMapper mapper)
    {
        _matchRepository = matchRepository;
        _mapper = mapper;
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
        // map model to new match object
        var match = _mapper.Map<Match>(model);

        // save match
        return await _matchRepository.Create(match);
    }

    public async Task Update(int id, UpdateRequest model)
    {
        var match = await _matchRepository.GetById(id);

        if (match == null)
            throw new KeyNotFoundException("match not found");

        // copy model props to match
        _mapper.Map(model, match);

        // save match
        await _matchRepository.Update(match);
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