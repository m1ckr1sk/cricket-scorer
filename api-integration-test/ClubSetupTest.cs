using System.Net;
using System.Text.Json;
using FluentAssertions;

namespace APITest;

[Collection("Sequential")]
public class ClubSetupTest : IDisposable
{
    private readonly HttpClient _httpClient = new() { BaseAddress = new Uri("http://localhost:4000") };

    public ClubSetupTest()
    {
        TestHelpers.AuthenticateAsAdminAsync(_httpClient).GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        foreach (var path in new[] { "/match", "/team", "/player", "/club" })
            _httpClient.DeleteAsync(path).GetAwaiter().GetResult();
    }

    [Fact]
    public async Task GivenClub_WhenAddingASquad_ThenEveryPlayerIsAddedToThatClub()
    {
        var clubId = await Create("/club", new { name = "Squad Club" }, "clubId");

        // Two players can share a name.
        var response = await Post("/player/bulk", new { clubId, names = new[] { " Alice O'Neil ", "Bob", "Bob" } });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ReadJson(response)).GetProperty("playerIds").GetArrayLength().Should().Be(3);
        (await PlayerNames(clubId)).Should().BeEquivalentTo("Alice O'Neil", "Bob", "Bob");
    }

    [Theory]
    [InlineData(0, 5, "add between 1 and 50 players at a time")]
    [InlineData(51, 5, "add between 1 and 50 players at a time")]
    [InlineData(2, 0, "player names must be between 1 and 100 characters")]
    [InlineData(2, 101, "player names must be between 1 and 100 characters")]
    public async Task GivenUnusableSquad_WhenAdding_ThenNobodyIsAdded(int count, int lastNameLength, string expectedMessage)
    {
        var clubId = await Create("/club", new { name = "Squad Club" }, "clubId");
        var names = Enumerable.Range(1, count).Select(number => $"Player {number}").ToArray();
        if (count > 0)
            names[^1] = new string('x', lastNameLength);

        await AssertRefused(await Post("/player/bulk", new { clubId, names }), expectedMessage);
        (await PlayerNames(clubId)).Should().BeEmpty();
    }

    [Fact]
    public async Task GivenUnknownClub_WhenAddingASquad_ThenItIsRefused()
    {
        await AssertRefused(await Post("/player/bulk", new { clubId = 0, names = new[] { "Alice" } }), "club not found");
    }

    [Fact]
    public async Task GivenSignedOutVisitor_WhenAddingASquad_ThenItIsUnauthorized()
    {
        using var visitor = new HttpClient { BaseAddress = _httpClient.BaseAddress };
        using var content = TestHelpers.GetJsonStringContent(new { clubId = 1, names = new[] { "Alice" } });

        (await visitor.PostAsync("/player/bulk", content)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GivenRecordsInUse_WhenDeleting_ThenTheReasonIsGiven()
    {
        var clubId = await Create("/club", new { name = "Busy Club" }, "clubId");
        var teamId = await Create("/team", new { name = "1st XI", clubId }, "teamId");
        var otherTeamId = await Create("/team", new { name = "2nd XI", clubId }, "teamId");
        var playerId = await Create("/player", new { name = "Alice", clubId }, "playerId");
        var setup = await Post("/match/setup", new
        {
            name = "Club match", matchType = "T20", oversPerInnings = 20, venue = "Lords", date = "2026-08-01", startTime = "2026-08-01T12:00:00",
            homeTeamId = teamId, awayTeamId = otherTeamId,
            homeTeamSelections = new[] { new { playerId, isPlayingXi = true } },
            awayTeamSelections = Array.Empty<object>()
        });
        setup.StatusCode.Should().Be(HttpStatusCode.OK, await setup.Content.ReadAsStringAsync());

        await AssertRefused(await _httpClient.DeleteAsync($"/club/{clubId}"), "This club still has teams or players. Delete those first.");
        await AssertRefused(await _httpClient.DeleteAsync($"/team/{teamId}"), "This team is part of a match, so it cannot be deleted.");
        await AssertRefused(await _httpClient.DeleteAsync($"/player/{playerId}"), "This player has been picked for a match, so they cannot be deleted.");
    }

    [Fact]
    public async Task GivenRecordsInUse_WhenDeletingAll_ThenTheReasonIsGiven()
    {
        var clubId = await Create("/club", new { name = "Busy Club" }, "clubId");
        await Create("/team", new { name = "1st XI", clubId }, "teamId");

        await AssertRefused(await _httpClient.DeleteAsync("/club"), "Some clubs still have teams or players. Delete those first.");
    }

    [Theory]
    [InlineData("/club/0")]
    [InlineData("/team/0")]
    [InlineData("/player/0")]
    [InlineData("/match/0")]
    public async Task GivenNoSuchRecord_WhenDeleting_ThenItIsNotFound(string path)
    {
        (await _httpClient.DeleteAsync(path)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("/club")]
    [InlineData("/team")]
    [InlineData("/player")]
    public async Task GivenNames_WhenCreating_ThenTheLongestThatFitsIsAcceptedAndOneMoreIsRefused(string path)
    {
        var clubId = await Create("/club", new { name = "Names Club" }, "clubId");

        (await Post(path, new { name = new string('x', 100), clubId })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Post(path, new { name = new string('x', 101), clubId })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private async Task<HttpResponseMessage> Post(string path, object body)
    {
        using var content = TestHelpers.GetJsonStringContent(body);
        return await _httpClient.PostAsync(path, content);
    }

    private async Task<int> Create(string path, object body, string idName)
    {
        var response = await Post(path, body);
        response.EnsureSuccessStatusCode();
        return (await ReadJson(response)).GetProperty(idName).GetInt32();
    }

    private async Task<List<string?>> PlayerNames(int clubId)
    {
        var players = JsonDocument.Parse(await _httpClient.GetStringAsync("/player")).RootElement;
        return players.EnumerateArray()
            .Where(player => player.GetProperty("clubId").GetInt32() == clubId)
            .Select(player => player.GetProperty("name").GetString())
            .ToList();
    }

    private static async Task<JsonElement> ReadJson(HttpResponseMessage response)
        => JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private static async Task AssertRefused(HttpResponseMessage response, string expectedMessage)
    {
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ReadJson(response)).GetProperty("message").GetString().Should().Be(expectedMessage);
    }
}
