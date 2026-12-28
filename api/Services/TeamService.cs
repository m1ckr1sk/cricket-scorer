namespace WebApi.Services;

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
    private IClubRepository _clubRepository;

    public TeamService(
        ITeamRepository teamRepository,
        IClubRepository clubRepository)
    {
        _teamRepository = teamRepository;
        _clubRepository = clubRepository;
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
        if (await _clubRepository.GetById(model.ClubId!.Value) == null)
            throw new AppException("club not found");

        // map model to new team object
        var team = model.ToTeam();

        // save team
        return await _teamRepository.Create(team);
    }

    public async Task Update(int id, UpdateRequest model)
    {
        var team = await _teamRepository.GetById(id);

        if (team == null)
            throw new KeyNotFoundException("Team not found");

        if (model.ClubId.HasValue && await _clubRepository.GetById(model.ClubId.Value) == null)
            throw new AppException("club not found");

        // copy model props to team
        model.ApplyTo(team);

        // save team
        await _teamRepository.Update(team);
    }

    public async Task Delete(int id)
    {
        if (await _teamRepository.GetById(id) == null)
            throw new KeyNotFoundException("Team not found");

        await DeleteGuard.Run(
            () => _teamRepository.Delete(id),
            "This team is part of a match, so it cannot be deleted.");
    }

    public async Task DeleteAll()
    {
        await DeleteGuard.Run(
            _teamRepository.DeleteAll,
            "Some teams are part of a match, so they cannot be deleted.");
    }
}
