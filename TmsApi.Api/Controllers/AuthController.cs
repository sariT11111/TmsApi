using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using TmsApi.Domain.Entities;

namespace TmsApi.Api.Controllers;

[ApiController]
[Route("api/{version:apiVersion}/auth")]
public class AuthController : ControllerBase
{
    private readonly UserManager<TmsUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly IWebHostEnvironment _env;

    public AuthController(
        UserManager<TmsUser> userManager,
        RoleManager<IdentityRole> roleManager,
        IWebHostEnvironment env)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _env = env;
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

        var token =
            "header.payload.signature-demo-token";

        Response.Cookies.Append(
            "tms_auth",
            token,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = !_env.IsDevelopment(),
                SameSite = SameSiteMode.Strict,
                Expires =
                    DateTimeOffset.UtcNow.AddHours(2)
            });

        return Ok(new
        {
            displayName =
                $"{user.FirstName} {user.LastName}".Trim(),
            role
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