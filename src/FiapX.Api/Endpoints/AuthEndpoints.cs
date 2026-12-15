using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using FiapX.Api.Contracts;
using FiapX.Application.Services;
using Microsoft.IdentityModel.Tokens;

namespace FiapX.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/auth/register", async (RegisterRequest request, UserService users, CancellationToken cancellationToken) =>
        {
            var result = await users.RegisterAsync(request.Email, request.Password, cancellationToken);
            return result switch
            {
                RegistrationResult.Created => Results.Ok(new { message = "Conta criada. Faça login para continuar." }),
                RegistrationResult.EmailAlreadyUsed => Results.Conflict(new { error = "E-mail já cadastrado." }),
                _ => Results.BadRequest(new { error = "Informe um e-mail válido e senha com pelo menos 10 caracteres." })
            };
        });

        endpoints.MapPost("/auth/login", async (LoginRequest request, UserService users, IConfiguration config, SymmetricSecurityKey signingKey, CancellationToken cancellationToken) =>
        {
            var user = await users.AuthenticateAsync(request.Email, request.Password, cancellationToken);
            if (user is null) return Results.Unauthorized();
            var claims = new[] { new Claim("user_id", user.Id.ToString()), new Claim(JwtRegisteredClaimNames.Email, user.Email) };
            var token = new JwtSecurityToken(config["Jwt:Issuer"], config["Jwt:Audience"], claims,
                expires: DateTime.UtcNow.AddHours(8),
                signingCredentials: new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256));
            return Results.Ok(new { access_token = new JwtSecurityTokenHandler().WriteToken(token), expires_in = 28800 });
        });
        return endpoints;
    }
}
