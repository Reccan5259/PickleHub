namespace PickleHub.Models;

// Shapes of the JSON data the browser sends to the server.
// Fields are nullable so the server can return friendly messages when something is missing.

public record RegisterRequest(string? FullName, string? Email, string? ContactNumber, string? Password, string? ConfirmPassword);

public record LoginRequest(string? Email, string? Password);

// Used by the admin to block / unblock a slot.
public record SlotRequest(int CourtId, DateOnly Date, int StartHour);

// Used by a player to book a slot.
public record CreateReservationRequest(int CourtId, DateOnly Date, int StartHour, string? PaymentMethod, string? PaymentReference);

public record CancelRequest(string? Reason);

public record PaymentStatusRequest(string? Status);

public record UpdateProfileRequest(string? FullName, string? ContactNumber);

public record ChangePasswordRequest(string? CurrentPassword, string? NewPassword, string? ConfirmPassword);

public record CourtRateRequest(int HourlyRate);