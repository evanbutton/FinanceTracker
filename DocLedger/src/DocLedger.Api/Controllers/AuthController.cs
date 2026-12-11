using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using DocLedger.Api.Auth;
using DocLedger.Api.Dtos;
using DocLedger.Core.Entities;
using DocLedger.Core.Interfaces;

namespace DocLedger.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(
    IUserService users,
    IFieldService fields,
    IPasswordHasher<User> hasher,
    ITokenService tokens) : ControllerBase
{
    [HttpPost("register")]
    public async Task<ActionResult<AuthResponse>> Register(RegisterRequest request, CancellationToken ct)
    {
        var email = NormalizeEmail(request.Email);

        if (await users.FindByEmailAsync(email, ct) is not null)
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "That email is already registered.");

        var user = await users.CreateAsync(
            email,
            request.DisplayName.Trim(),
            hasher.HashPassword(new User { Email = email }, request.Password),
            ct);
        await fields.SeedDefaultsAsync(user.Id, ct);

        return Ok(ToResponse(user));
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(NormalizeEmail(request.Email), ct);

        // Same response for "no such user" and "wrong password" so the endpoint can't be used to enumerate accounts.
        if (user is null ||
            hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
        {
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Invalid email or password.");
        }

        return Ok(ToResponse(user));
    }

    private AuthResponse ToResponse(User user)
    {
        var (token, expires) = tokens.Create(user);
        return new AuthResponse(token, expires, user.DisplayName);
    }

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}
