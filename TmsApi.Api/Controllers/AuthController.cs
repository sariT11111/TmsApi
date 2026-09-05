using Microsoft.AspNetCore.Mvc;

namespace TmsApi.Api.Controllers;

[ApiController]
[Route("api/{version:apiVersion}/auth")]
public class AuthController : ControllerBase
{
    private readonly IWebHostEnvironment env;

    public AuthController(IWebHostEnvironment env)
    {
        this.env = env;
    }

    [HttpPost("login")]
    public IActionResult Login(
        TmsApi.Application.Dtos.LoginRequest request)
    {
        if (request.Username != "admin" ||
            request.Password != "Password123!")
        {
            return Unauthorized(new
            {
                message = "Invalid username or password."
            });
        }

        var token = "header.payload.signature-demo-token";

        Response.Cookies.Append(
            "tms_auth",
            token,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = !env.IsDevelopment(),
                SameSite = SameSiteMode.Strict,
                Expires = DateTimeOffset.UtcNow.AddHours(2)
            });

        return Ok(new
        {
            displayName = "System Admin",
            role = "Admin"
        });
    }

    [HttpGet("me")]
    public IActionResult Me()
    {
        if (!Request.Cookies.TryGetValue("tms_auth", out _))
        {
            return Unauthorized();
        }

        return Ok(new
        {
            displayName = "System Admin",
            role = "Admin"
        });
    }
}