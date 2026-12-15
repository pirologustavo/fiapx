using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using FiapX.Api;
using FiapX.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace FiapX.Api.Tests;

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = "integration-test-signing-key-at-least-32-characters",
            ["Jwt:Issuer"] = "fiapx", ["Jwt:Audience"] = "fiapx-client",
            ["ConnectionStrings:Database"] = "Host=localhost;Database=unused;Username=unused;Password=unused"
        }));
    }
}

public class ApiIntegrationTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;
    private readonly ApiFactory _factory;
    public ApiIntegrationTests(ApiFactory factory) { _factory = factory; _client = factory.CreateClient(); }

    [Fact]
    public async Task RegisterLoginAndListVideos_RequiresAuthentication()
    {
        var email = $"{Guid.NewGuid():N}@example.test";
        var register = await _client.PostAsJsonAsync("/auth/register", new { email, password = "senha-local-123" });
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);
        var storedUser = await _factory.Services.GetRequiredService<AppDbContext>().Users.SingleAsync(x => x.Email == email);
        Assert.True(BCrypt.Net.BCrypt.Verify("senha-local-123", storedUser.PasswordHash));
        var login = await _client.PostAsJsonAsync("/auth/login", new { email, password = "senha-local-123" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = await login.Content.ReadFromJsonAsync<TokenResponse>();
        Assert.False(string.IsNullOrWhiteSpace(token?.AccessToken));
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.AccessToken);
        var list = await _client.GetAsync("/videos");
        Assert.True(list.StatusCode == HttpStatusCode.OK,
            $"GET /videos returned {(int)list.StatusCode}; WWW-Authenticate: {string.Join(",", list.Headers.WwwAuthenticate)}; body: {await list.Content.ReadAsStringAsync()}");
        Assert.Equal("[]", await list.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task RegisterRejectsWeakPassword()
    {
        var response = await _client.PostAsJsonAsync("/auth/register", new { email = "weak@example.test", password = "short" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private sealed record TokenResponse([property: JsonPropertyName("access_token")] string AccessToken);
}
