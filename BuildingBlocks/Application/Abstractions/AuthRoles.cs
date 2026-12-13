namespace BuildingBlocks.Application.Abstractions;

public static class AuthRoles
{
    public const string Member = "Member";
    public const string Organizer = "Organizer";
    public const string Moderator = "Moderator";
    public const string Admin = "Admin";

    public const string ModeratorOrAdmin = $"{Moderator},{Admin}";
    public const string OrganizerOrAdmin = $"{Organizer},{Admin}";
}
