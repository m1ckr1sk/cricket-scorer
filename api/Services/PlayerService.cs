namespace WebApi.Services;

using AutoMapper;
using BCrypt.Net;
using WebApi.Entities;
using WebApi.Helpers;
using WebApi.Models.Players;
using WebApi.Repositories;

public interface IPlayerService
{
    Task<IEnumerable<Player>> GetAll();
    Task<Player> GetById(int id);
    Task<int> Create(CreateRequest model);
    Task Update(int id, UpdateRequest model);
    Task Delete(int id);
    Task DeleteAll();
}

public class PlayerService : IPlayerService
{
    private IPlayerRepository _playerRepository;
    private IClubRepository _clubRepository;
    private readonly IMapper _mapper;

    public PlayerService(
        IPlayerRepository playerRepository,
        IClubRepository clubRepository,
        IMapper mapper)
    {
        _playerRepository = playerRepository;
        _clubRepository = clubRepository;
        _mapper = mapper;
    }

    public async Task<IEnumerable<Player>> GetAll()
    {
        return await _playerRepository.GetAll();
    }

    public async Task<Player> GetById(int id)
    {
        var player = await _playerRepository.GetById(id);

        if (player == null)
            throw new KeyNotFoundException("player not found");

        return player;
    }

    public async Task<int> Create(CreateRequest model)
    {
        if (await _clubRepository.GetById(model.ClubId!.Value) == null)
            throw new AppException("club not found");

        // map model to new player object
        var player = _mapper.Map<Player>(model);

        // save player
        return await _playerRepository.Create(player);
    }

    public async Task Update(int id, UpdateRequest model)
    {
        var player = await _playerRepository.GetById(id);

        if (player == null)
            throw new KeyNotFoundException("player not found");

        if (model.ClubId.HasValue && await _clubRepository.GetById(model.ClubId.Value) == null)
            throw new AppException("club not found");

        // copy model props to player
        _mapper.Map(model, player);

        // save player
        await _playerRepository.Update(player);
    }

    public async Task Delete(int id)
    {
        await _playerRepository.Delete(id);
    }

    public async Task DeleteAll()
    {
        await _playerRepository.DeleteAll();
    }
}
