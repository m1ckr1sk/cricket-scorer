namespace WebApi.Helpers;

using AutoMapper;
using WebApi.Entities;
using WebApi.Models.Clubs;
using WebApi.Models.Teams;
using WebApi.Models.Players;

public class AutoMapperProfile : Profile
{
    public AutoMapperProfile()
    {
        // CreateRequest -> Club
        CreateMap<Models.Clubs.CreateRequest, Club>();

        // UpdateRequest -> Club
        CreateMap<Models.Clubs.UpdateRequest, Club>()
            .ForAllMembers(x => x.Condition(
                (src, dest, prop) =>
                {
                    if (prop == null) return false;
                    if (prop.GetType() == typeof(string) && string.IsNullOrEmpty((string)prop)) return false;

                    return true;
                }
            ));

        // CreateRequest -> Team
        CreateMap<Models.Teams.CreateRequest, Team>();

        // UpdateRequest -> Team
        CreateMap<Models.Teams.UpdateRequest, Team>()
            .ForAllMembers(x => x.Condition(
                (src, dest, prop) =>
                {
                    // ignore both null & empty string properties
                    if (prop == null) return false;
                    if (prop.GetType() == typeof(string) && string.IsNullOrEmpty((string)prop)) return false;

                    
                    return true;
                }
            ));

        // CreateRequest -> Player
        CreateMap<Models.Players.CreateRequest, Player>();

        // UpdateRequest -> Team
        CreateMap<Models.Players.UpdateRequest, Player>()
            .ForAllMembers(x => x.Condition(
                (src, dest, prop) =>
                {
                    // ignore both null & empty string properties
                    if (prop == null) return false;
                    if (prop.GetType() == typeof(string) && string.IsNullOrEmpty((string)prop)) return false;


                    return true;
                }
            ));

        // CreateRequest -> Match
        CreateMap<Models.Matches.CreateRequest, Match>();

        // UpdateRequest -> Match
        CreateMap<Models.Matches.UpdateRequest, Match>()
            .ForAllMembers(x => x.Condition(
                (src, dest, prop) =>
                {
                    // ignore both null & empty string properties
                    if (prop == null) return false;
                    if (prop.GetType() == typeof(string) && string.IsNullOrEmpty((string)prop)) return false;


                    return true;
                }
            ));

        // SetupRequest -> Match
        CreateMap<Models.Matches.SetupRequest, Match>();
    }
}
