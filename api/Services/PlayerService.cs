namespace WebApi.Services;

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
    Task<IReadOnlyList<int>> CreateMany(CreateManyRequest model);
    Task Update(int id, UpdateRequest model);
    Task Delete(int id);
    Task DeleteAll();
}

public class PlayerService : IPlayerService
{
    private const int MaxPlayersPerRequest = 50;
    private const int MaxNameLength = 100;

    private IPlayerRepository _playerRepository;
    private IClubRepository _clubRepository;

    public PlayerService(
        IPlayerRepository playerRepository,
        IClubRepository clubRepository)
    {
        _playerRepository = playerRepository;
        _clubRepository = clubRepository;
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
        var player = model.ToPlayer();

        // save player
        return await _playerRepository.Create(player);
    }

    /// <summary>Adds a whole squad in one go: either every player is added or none are.</summary>
    public async Task<IReadOnlyList<int>> CreateMany(CreateManyRequest model)
    {
        var names = model.Names!.Select(name => (name ?? string.Empty).Trim()).ToArray();

        if (names.Length is 0 or > MaxPlayersPerRequest)
            throw new AppException("add between 1 and {0} players at a time", MaxPlayersPerRequest);

        if (names.Any(name => name.Length is 0 or > MaxNameLength))
            throw new AppException("player names must be between 1 and {0} characters", MaxNameLength);

        if (await _clubRepository.GetById(model.ClubId!.Value) == null)
            throw new AppException("club not found");

        return await _playerRepository.CreateMany(model.ClubId.Value, names);
    }

    public async Task Update(int id, UpdateRequest model)
    {
        var player = await _playerRepository.GetById(id);

        if (player == null)
            throw new KeyNotFoundException("player not found");

        if (model.ClubId.HasValue && await _clubRepository.GetById(model.ClubId.Value) == null)
            throw new AppException("club not found");

        // copy model props to player
        model.ApplyTo(player);

        // save player
        await _playerRepository.Update(player);
    }

    public async Task Delete(int id)
    {
        if (await _playerRepository.GetById(id) == null)
            throw new KeyNotFoundException("player not found");

        await DeleteGuard.Run(
            () => _playerRepository.Delete(id),
            "This player has been picked for a match, so they cannot be deleted.");
    }

    public async Task DeleteAll()
    {
        await DeleteGuard.Run(
            _playerRepository.DeleteAll,
            "Some players have been picked for a match, so they cannot be deleted.");
    }
}
