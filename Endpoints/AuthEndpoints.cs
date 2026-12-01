using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using PickleHub.Data;
using PickleHub.Models;
using PickleHub.Services;

namespace PickleHub.Endpoints;

// Create Account, Login, Logout, and "who am I?"
public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/auth");

        group.MapPost("/register", RegisterAsync);
        group.MapPost("/login", LoginAsync);
        // "(Delegate)" makes sure the result of LogoutAsync is sent back to the browser.
        group.MapPost("/logout", (Delegate)LogoutAsync);
        group.MapGet("/me", GetCurrentUserAsync).RequireAuthorization();
    }

    // POST /api/auth/register
    private static async Task<IResult> RegisterAsync(RegisterRequest request, PickleHubDbContext db)
    {
        string fullName = (request.FullName ?? "").Trim();
        string email = InputRules.NormalizeEmail(request.Email);
        string contactInput = (request.ContactNumber ?? "").Trim();
        string? contactNumber = InputRules.NormalizeMobile(contactInput);
        string password = request.Password ?? "";
        string confirmPassword = request.ConfirmPassword ?? "";

        // Field name -> error message (field names match the input ids in register.html)
        var errors = new Dictionary<string, string>();

        if (fullName == "") errors["fullName"] = "Please enter your full name.";
        else if (fullName.Length > 100) errors["fullName"] = "Full name must be 100 characters or fewer.";

        if (email == "") errors["email"] = "Please enter your email address.";
        else if (!InputRules.IsValidEmail(email)) errors["email"] = "Please enter a valid email address (example: name@example.com).";

        if (contactInput == "") errors["contactNumber"] = "Please enter your mobile number.";
        else if (contactNumber == null) errors["contactNumber"] = "Please enter a valid Philippine mobile number (example: 09171234567).";

        if (password == "") errors["password"] = "Please enter a password.";
        else if (!InputRules.IsStrongPassword(password)) errors["password"] = "Password is too weak. Use 8–128 characters with at least one letter and one number.";

        if (confirmPassword == "") errors["confirmPassword"] = "Please confirm your password.";
        else if (confirmPassword != password) errors["confirmPassword"] = "Passwords do not match.";

        if (!errors.ContainsKey("email") && await db.Users.AnyAsync(u => u.Email == email))
        {
            errors["email"] = "An account with this email already exists.";
        }

        if (errors.Count > 0)
        {
            return Results.BadRequest(new { message = "Please fix the highlighted fields.", errors });
        }

        // New accounts are always Players. Admin accounts cannot be created from this page.
        var user = new User
        {
            FullName = fullName,
            Email = email,
            ContactNumber = contactNumber!,
            PasswordHash = PasswordHashing.Hash(password),
            Role = Roles.Player
        };
        db.Users.Add(user);

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Two sign-ups with the same email at the same moment.
            return Results.BadRequest(new
            {
                message = "Please fix the highlighted fields.",
                errors = new Dictionary<string, string> { ["email"] = "An account with this email already exists." }
            });
        }

        return Results.Ok(new { message = "Account created successfully. You can now log in." });
    }

    // POST /api/auth/login
    private static async Task<IResult> LoginAsync(LoginRequest request, PickleHubDbContext db, HttpContext http)
    {
        string email = InputRules.NormalizeEmail(request.Email);
        string password = request.Password ?? "";

        if (email == "" || password == "")
        {
            return Results.BadRequest(new { message = "Please enter your email address and password." });
        }

        User? user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);

        // Same message for "no such email" and "wrong password",
        // so the page does not reveal which emails have accounts.
        if (user == null || !PasswordHashing.Verify(password, user.PasswordHash))
        {
            return Results.Json(new { message = "Invalid email or password." }, statusCode: StatusCodes.Status401Unauthorized);
        }

        // Facts about the user stored inside the encrypted login cookie.
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role)
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));

        string redirectUrl = user.Role == Roles.Admin ? "/admin-dashboard.html" : "/player-dashboard.html";
        return Results.Ok(new { fullName = user.FullName, email = user.Email, role = user.Role, redirectUrl });
    }

    // POST /api/auth/logout
    private static async Task<IResult> LogoutAsync(HttpContext http)
    {
        await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Results.Ok(new { message = "You have been logged out." });
    }

    // GET /api/auth/me   (reads the database, so name changes from My Profile show right away)
    private static async Task<IResult> GetCurrentUserAsync(ClaimsPrincipal principal, PickleHubDbContext db)
    {
        User? user = await db.Users.FindAsync(principal.GetUserId());
        if (user == null)
        {
            return Results.Unauthorized();
        }

        return Results.Ok(new
        {
            id = user.Id,
            fullName = user.FullName,
            email = user.Email,
            contactNumber = user.ContactNumber,
            role = user.Role
        });
    }

    // Reads the logged-in user's id from the login cookie.
    public static int GetUserId(this ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
}