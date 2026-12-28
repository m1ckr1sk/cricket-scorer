namespace WebApi.Services;

using WebApi.Helpers;
using WebApi.Entities;
using WebApi.Repositories;

public interface IClubService
{
    Task<IEnumerable<Club>> GetAll();
    Task<Club> GetById(int id);
    Task<int> Create(Models.Clubs.CreateRequest model);
    Task Update(int id, Models.Clubs.UpdateRequest model);
    Task Delete(int id);
    Task DeleteAll();
}

public class ClubService : IClubService
{
    private readonly IClubRepository _clubRepository;

    public ClubService(
        IClubRepository clubRepository)
    {
        _clubRepository = clubRepository;
    }

    public async Task<IEnumerable<Club>> GetAll()
    {
        return await _clubRepository.GetAll();
    }

    public async Task<Club> GetById(int id)
    {
        var club = await _clubRepository.GetById(id);

        if (club == null)
            throw new KeyNotFoundException("club not found");

        return club;
    }

    public async Task<int> Create(Models.Clubs.CreateRequest model)
    {
        var club = model.ToClub();
        return await _clubRepository.Create(club);
    }

    public async Task Update(int id, Models.Clubs.UpdateRequest model)
    {
        var club = await _clubRepository.GetById(id);

        if (club == null)
            throw new KeyNotFoundException("club not found");

        model.ApplyTo(club);
        await _clubRepository.Update(club);
    }

    public async Task Delete(int id)
    {
        if (await _clubRepository.GetById(id) == null)
            throw new KeyNotFoundException("club not found");

        await DeleteGuard.Run(
            () => _clubRepository.Delete(id),
            "This club still has teams or players. Delete those first.");
    }

    public async Task DeleteAll()
    {
        await DeleteGuard.Run(
            _clubRepository.DeleteAll,
            "Some clubs still have teams or players. Delete those first.");
    }
}
