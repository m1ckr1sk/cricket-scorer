namespace WebApi.Services;

using AutoMapper;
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
    private readonly IMapper _mapper;

    public ClubService(
        IClubRepository clubRepository,
        IMapper mapper)
    {
        _clubRepository = clubRepository;
        _mapper = mapper;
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
        var club = _mapper.Map<Club>(model);
        return await _clubRepository.Create(club);
    }

    public async Task Update(int id, Models.Clubs.UpdateRequest model)
    {
        var club = await _clubRepository.GetById(id);

        if (club == null)
            throw new KeyNotFoundException("club not found");

        _mapper.Map(model, club);
        await _clubRepository.Update(club);
    }

    public async Task Delete(int id)
    {
        await _clubRepository.Delete(id);
    }

    public async Task DeleteAll()
    {
        await _clubRepository.DeleteAll();
    }
}
