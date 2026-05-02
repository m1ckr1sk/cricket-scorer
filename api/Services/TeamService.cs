namespace WebApi.Services;

using AutoMapper;
using BCrypt.Net;
using WebApi.Entities;
using WebApi.Helpers;
using WebApi.Models.Teams;
using WebApi.Repositories;

public interface ITeamService
{
    Task<IEnumerable<Team>> GetAll();
    Task<Team> GetById(int id);
    Task<int> Create(CreateRequest model);
    Task Update(int id, UpdateRequest model);
    Task Delete(int id);
    Task DeleteAll();
}

public class TeamService : ITeamService
{
    private ITeamRepository _teamRepository;
    private readonly IMapper _mapper;

    public TeamService(
        ITeamRepository teamRepository,
        IMapper mapper)
    {
        _teamRepository = teamRepository;
        _mapper = mapper;
    }

    public async Task<IEnumerable<Team>> GetAll()
    {
        return await _teamRepository.GetAll();
    }

    public async Task<Team> GetById(int id)
    {
        var team = await _teamRepository.GetById(id);

        if (team == null)
            throw new KeyNotFoundException("Team not found");

        return team;
    }

    public async Task<int> Create(CreateRequest model)
    {
        // map model to new team object
        var team = _mapper.Map<Team>(model);

        // save team
        return await _teamRepository.Create(team);
    }

    public async Task Update(int id, UpdateRequest model)
    {
        var team = await _teamRepository.GetById(id);

        if (team == null)
            throw new KeyNotFoundException("Team not found");

        // copy model props to team
        _mapper.Map(model, team);

        // save team
        await _teamRepository.Update(team);
    }

    public async Task Delete(int id)
    {
        await _teamRepository.Delete(id);
    }

    public async Task DeleteAll()
    {
        await _teamRepository.DeleteAll();
    }
}