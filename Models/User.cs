using System.ComponentModel.DataAnnotations;

namespace PickleHub.Models;

// A person who can log in: either a Player or an Admin.
public class User
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string FullName { get; set; } = "";

    // Always stored in lowercase so "Juan@Example.com" and "juan@example.com" match.
    [Required, MaxLength(254)]
    public string Email { get; set; } = "";

    // Philippine mobile number, always stored as 11 digits: 09XXXXXXXXX
    [Required, MaxLength(11)]
    public string ContactNumber { get; set; } = "";

    // Never the real password: this is a salted PBKDF2 hash (see Services/PasswordHashing.cs).
    [Required, MaxLength(200)]
    public string PasswordHash { get; set; } = "";

    [Required, MaxLength(20)]
    public string Role { get; set; } = Roles.Player;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

// Role names used for login and access control.
public static class Roles
{
    public const string Player = "Player";
    public const string Admin = "Admin";
}