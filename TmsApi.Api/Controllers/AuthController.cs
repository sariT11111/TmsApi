using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using TmsApi.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using TmsApi.Infrastructure.Persistence;
using TmsApi.Infrastructure.Services;
namespace TmsApi.Api.Controllers;

[ApiController]
[Route("api/{version:apiVersion}/auth")]
public class AuthController : ControllerBase
{
    private readonly UserManager<TmsUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
  private readonly IWebHostEnvironment _env;
private readonly TmsDbContext _context;
private readonly TokenService _tokenService;

    public AuthController(
        UserManager<TmsUser> userManager,
        RoleManager<IdentityRole> roleManager,
        IWebHostEnvironment env,
        TmsDbContext context,
        TokenService tokenService)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _env = env;
        _context = context;
        _tokenService = tokenService;
    }

    // ============================================================
    // REGISTER
    // ============================================================

    [HttpPost("register")]
    public async Task<IActionResult> Register(
        RegisterRequest request)
    {
        var existingUser = await _userManager.FindByEmailAsync(
            request.Email);

        if (existingUser is not null)
        {
            return Conflict(new
            {
                message = "A user with this email already exists."
            });
        }

        var user = new TmsUser
        {
            UserName = request.Email,
            Email = request.Email,
            FirstName = request.FirstName,
            LastName = request.LastName,
            Department = request.Department
        };

        var result = await _userManager.CreateAsync(
            user,
            request.Password);

        if (!result.Succeeded)
        {
            return BadRequest(new
            {
                errors = result.Errors.Select(e => new
                {
                    code = e.Code,
                    description = e.Description
                })
            });
        }

        if (!string.IsNullOrWhiteSpace(request.Role))
        {
            if (!await _roleManager.RoleExistsAsync(request.Role))
            {
                await _roleManager.CreateAsync(
                    new IdentityRole(request.Role));
            }

            await _userManager.AddToRoleAsync(
                user,
                request.Role);
        }

        return Ok(new
        {
            message = "Registration successful.",
            userId = user.Id,
            displayName =
                $"{user.FirstName} {user.LastName}".Trim(),
            role = request.Role
        });
    }

    // ============================================================
    // LOGIN
    // ============================================================

    [HttpPost("login")]
    public async Task<IActionResult> Login(
        LoginRequest request)
    {
        var user = await _userManager.FindByEmailAsync(
            request.Email);

        if (user is null)
        {
            return Unauthorized(new
            {
                message = "Invalid email or password."
            });
        }

        if (await _userManager.IsLockedOutAsync(user))
        {
            return StatusCode(
                StatusCodes.Status423Locked,
                new
                {
                    message =
                        "Account is locked. Try again later."
                });
        }

        var passwordValid =
            await _userManager.CheckPasswordAsync(
                user,
                request.Password);

        if (!passwordValid)
        {
            await _userManager.AccessFailedAsync(user);

            if (await _userManager.IsLockedOutAsync(user))
            {
                return StatusCode(
                    StatusCodes.Status423Locked,
                    new
                    {
                        message =
                            "Account is locked because of too many failed attempts."
                    });
            }

            return Unauthorized(new
            {
                message = "Invalid email or password."
            });
        }

        await _userManager.ResetAccessFailedCountAsync(user);
var roles = await _userManager.GetRolesAsync(user);

var role = roles.FirstOrDefault() ?? "User";

var accessToken = _tokenService.GenerateJwt(user, roles);

var refreshToken = new RefreshToken
{
    Token = Guid.NewGuid().ToString("N"),
    UserId = user.Id,
    ExpiresAt = DateTime.UtcNow.AddDays(7),
    IsUsed = false,
    IsRevoked = false
};

_context.RefreshTokens.Add(refreshToken);
await _context.SaveChangesAsync();

    

       return Ok(new
{
    accessToken,
    refreshToken = refreshToken.Token
});
    }
// ============================================================
// REFRESH TOKEN
// ============================================================

public record RefreshRequest(string RefreshToken);

[HttpPost("refresh")]
public async Task<IActionResult> Refresh(
    [FromBody] RefreshRequest request)
{
    var storedToken = await _context.RefreshTokens
        .FirstOrDefaultAsync(
            rt => rt.Token == request.RefreshToken);

    if (storedToken == null)
    {
        return Unauthorized(new
        {
            detail = "Invalid refresh token."
        });
    }

    // Token was already used → possible token theft
    if (storedToken.IsUsed)
    {
        var userTokens = await _context.RefreshTokens
            .Where(rt => rt.UserId == storedToken.UserId)
            .ToListAsync();

        foreach (var token in userTokens)
        {
            token.IsRevoked = true;
        }

        await _context.SaveChangesAsync();

        return Unauthorized(new
        {
            detail =
                "Token theft detected. All user sessions revoked."
        });
    }

    // Token expired or revoked
    if (storedToken.IsRevoked ||
        storedToken.ExpiresAt < DateTime.UtcNow)
    {
        return Unauthorized(new
        {
            detail = "Refresh token expired or revoked."
        });
    }

    // Mark old token as used
    storedToken.IsUsed = true;

    // Create new refresh token
    var newRefreshToken = new RefreshToken
    {
        Token = Guid.NewGuid().ToString("N"),
        UserId = storedToken.UserId,
        ExpiresAt = DateTime.UtcNow.AddDays(7),
        IsUsed = false,
        IsRevoked = false
    };

    _context.RefreshTokens.Add(newRefreshToken);

    var user = await _userManager.FindByIdAsync(
        storedToken.UserId);

    if (user == null)
    {
        return Unauthorized(new
        {
            detail = "User not found."
        });
    }

    var roles = await _userManager.GetRolesAsync(user);

    var newAccessToken =
        _tokenService.GenerateJwt(user, roles);

    await _context.SaveChangesAsync();

    return Ok(new
    {
        accessToken = newAccessToken,
        refreshToken = newRefreshToken.Token
    });
}
    // ============================================================
    // CURRENT USER
    // ============================================================

    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        if (!Request.Cookies.ContainsKey("tms_auth"))
        {
            return Unauthorized();
        }

        // Demo cookie authentication for this lab.
        // The next authentication sessions can replace this
        // with a real Identity authentication cookie/JWT.

        return Ok(new
        {
            displayName = "Authenticated User",
            role = "User"
        });
    }
}

// ============================================================
// REQUEST MODELS
// ============================================================

public class RegisterRequest
{
    public string Email { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public string? Department { get; set; }

    public string? Role { get; set; }
}

public class LoginRequest
{
    public string Email { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;
}