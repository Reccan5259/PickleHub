using System.Security.Claims;
using PickleHub.Data;
using PickleHub.Models;
using PickleHub.Services;

namespace PickleHub.Endpoints;

// My Profile: view and edit your details, and change your password.
public static class ProfileEndpoints
{
    public static void MapProfileEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/profile").RequireAuthorization();

        group.MapGet("", GetProfileAsync);
        group.MapPost("", UpdateProfileAsync);
        group.MapPost("/password", ChangePasswordAsync);
    }

    // GET /api/profile
    private static async Task<IResult> GetProfileAsync(ClaimsPrincipal principal, PickleHubDbContext db)
    {
        User? user = await db.Users.FindAsync(principal.GetUserId());
        if (user == null)
        {
            return Results.Unauthorized();
        }

        return Results.Ok(new
        {
            fullName = user.FullName,
            email = user.Email,
            contactNumber = user.ContactNumber,
            role = user.Role,
            memberSince = DateOnly.FromDateTime(user.CreatedAtUtc.AddHours(8))
        });
    }

    // POST /api/profile   body: { "fullName": "...", "contactNumber": "09..." }
    private static async Task<IResult> UpdateProfileAsync(UpdateProfileRequest request, ClaimsPrincipal principal, PickleHubDbContext db)
    {
        User? user = await db.Users.FindAsync(principal.GetUserId());
        if (user == null)
        {
            return Results.Unauthorized();
        }

        string fullName = (request.FullName ?? "").Trim();
        string contactInput = (request.ContactNumber ?? "").Trim();
        string? contactNumber = InputRules.NormalizeMobile(contactInput);

        var errors = new Dictionary<string, string>();

        if (fullName == "") errors["profileName"] = "Please enter your full name.";
        else if (fullName.Length > 100) errors["profileName"] = "Full name must be 100 characters or fewer.";

        if (contactInput == "") errors["profileContact"] = "Please enter your mobile number.";
        else if (contactNumber == null) errors["profileContact"] = "Please enter a valid Philippine mobile number (example: 09171234567).";

        if (errors.Count > 0)
        {
            return Results.BadRequest(new { message = "Please fix the highlighted fields.", errors });
        }

        user.FullName = fullName;
        user.ContactNumber = contactNumber!;
        await db.SaveChangesAsync();

        return Results.Ok(new { message = "Your profile has been updated.", fullName = user.FullName, contactNumber = user.ContactNumber });
    }

    // POST /api/profile/password
    private static async Task<IResult> ChangePasswordAsync(ChangePasswordRequest request, ClaimsPrincipal principal, PickleHubDbContext db)
    {
        User? user = await db.Users.FindAsync(principal.GetUserId());
        if (user == null)
        {
            return Results.Unauthorized();
        }

        string currentPassword = request.CurrentPassword ?? "";
        string newPassword = request.NewPassword ?? "";
        string confirmPassword = request.ConfirmPassword ?? "";

        var errors = new Dictionary<string, string>();

        if (currentPassword == "") errors["currentPassword"] = "Please enter your current password.";
        else if (!PasswordHashing.Verify(currentPassword, user.PasswordHash)) errors["currentPassword"] = "Your current password is incorrect.";

        if (newPassword == "") errors["newPassword"] = "Please enter a new password.";
        else if (!InputRules.IsStrongPassword(newPassword)) errors["newPassword"] = "Password is too weak. Use 8–128 characters with at least one letter and one number.";
        else if (newPassword == currentPassword) errors["newPassword"] = "Your new password must be different from your current password.";

        if (confirmPassword == "") errors["confirmNewPassword"] = "Please confirm your new password.";
        else if (confirmPassword != newPassword) errors["confirmNewPassword"] = "Passwords do not match.";

        if (errors.Count > 0)
        {
            return Results.BadRequest(new { message = "Please fix the highlighted fields.", errors });
        }

        user.PasswordHash = PasswordHashing.Hash(newPassword);
        await db.SaveChangesAsync();

        return Results.Ok(new { message = "Your password has been changed. Use the new password next time you log in." });
    }
}