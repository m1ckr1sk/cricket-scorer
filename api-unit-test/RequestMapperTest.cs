using FluentAssertions;
using WebApi.Entities;
using WebApi.Helpers;

namespace UnitTest;

public class RequestMapperTest
{
    [Fact]
    public void GivenMissingAndEmptyValues_WhenUpdating_ThenExistingValuesAreKept()
    {
        var match = ExistingMatch();
        new WebApi.Models.Matches.UpdateRequest { Venue = "Oval", Name = "" }.ApplyTo(match);
        match.Should().BeEquivalentTo(ExistingMatch(), options => options.Excluding(entry => entry.Venue));
        match.Venue.Should().Be("Oval");

        var team = new Team { TeamId = 1, Name = "Firsts", ClubId = 2 };
        new WebApi.Models.Teams.UpdateRequest { Name = "" }.ApplyTo(team);
        team.Should().BeEquivalentTo(new Team { TeamId = 1, Name = "Firsts", ClubId = 2 });

        var player = new Player { PlayerId = 1, Name = "Alex", ClubId = 2 };
        new WebApi.Models.Players.UpdateRequest { ClubId = 3 }.ApplyTo(player);
        player.Should().BeEquivalentTo(new Player { PlayerId = 1, Name = "Alex", ClubId = 3 });
    }

    [Fact]
    public void GivenSetupWithoutToss_WhenApplied_ThenTheOldTossIsClearedAndOtherStateIsKept()
    {
        var match = ExistingMatch();
        new WebApi.Models.Matches.SetupRequest { Name = "New name" }.ApplyTo(match);

        match.Name.Should().Be("New name");
        match.TossWinnerTeamId.Should().BeNull();
        match.TossDecision.Should().BeNull();
        match.MatchId.Should().Be(1);
        match.Status.Should().Be("Live");
    }

    // Catches a property added to a request model but not to the mapper.
    [Theory]
    [InlineData(typeof(WebApi.Models.Matches.CreateRequest))]
    [InlineData(typeof(WebApi.Models.Matches.UpdateRequest))]
    [InlineData(typeof(WebApi.Models.Matches.SetupRequest))]
    public void GivenEveryValueIsSet_WhenMappingToMatch_ThenEveryMatchingPropertyIsCopied(Type requestType)
    {
        var request = Activator.CreateInstance(requestType)!;
        var shared = requestType.GetProperties().Where(property => typeof(Match).GetProperty(property.Name) != null).ToList();
        foreach (var property in shared)
        {
            var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            property.SetValue(request, type == typeof(string) ? property.Name : type == typeof(int) ? 7 : new DateTime(2026, 8, 1));
        }

        var match = new Match();
        switch (request)
        {
            case WebApi.Models.Matches.CreateRequest create: match = create.ToMatch(); break;
            case WebApi.Models.Matches.UpdateRequest update: update.ApplyTo(match); break;
            case WebApi.Models.Matches.SetupRequest setup: setup.ApplyTo(match); break;
        }

        shared.Should().NotBeEmpty();
        foreach (var property in shared)
            typeof(Match).GetProperty(property.Name)!.GetValue(match).Should().Be(property.GetValue(request), property.Name);
    }

    private static Match ExistingMatch() => new()
    {
        MatchId = 1, Name = "Final", MatchType = "T20", OversPerInnings = 20, Venue = "Lords",
        Date = new DateTime(2026, 7, 1), StartTime = new DateTime(2026, 7, 1, 12, 0, 0),
        HomeTeamId = 1, AwayTeamId = 2, TossWinnerTeamId = 1, TossDecision = "Bat", Status = "Live", Result = "In progress"
    };
}
