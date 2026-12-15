using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using FiapX.Api;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Prometheus;

var builder = WebApplication.CreateBuilder(args);
var maxUploadBytes = builder.Configuration.GetValue<long>("Uploads:MaxBytes", 524288000);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = maxUploadBytes + 1024 * 1024);
builder.Services.Configure<FormOptions>(options => options.MultipartBodyLengthLimit = maxUploadBytes + 1024 * 1024);
builder.Services.AddDbContext<AppDbContext>(o =>
{
    if (builder.Environment.IsEnvironment("Testing")) o.UseInMemoryDatabase("fiapx-tests");
    else o.UseNpgsql(builder.Configuration.GetConnectionString("Database"));
});
builder.Services.AddSingleton<VideoProcessor>();
builder.Services.AddSingleton<FailureNotifier>();
var jwtKey = builder.Configuration["Jwt:Key"] ?? throw new InvalidOperationException("Jwt:Key não configurada");
var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)) { KeyId = "fiapx-signing-key" };
builder.Services.AddSingleton(signingKey);
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.MapInboundClaims = false;
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidateAudience = true, ValidAudience = builder.Configuration["Jwt:Audience"],
        ValidateIssuerSigningKey = true, IssuerSigningKey = signingKey,
        ValidateLifetime = true, ClockSkew = TimeSpan.FromSeconds(30)
    };
});
builder.Services.AddAuthorization();
builder.Services.AddHealthChecks();
var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.EnsureCreatedAsync();
}

app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health");
app.UseMetricServer();
app.UseHttpMetrics();
app.MapPost("/auth/register", async (RegisterRequest request, AppDbContext db) =>
{
    if (request.Email.Length > 254 || !request.Email.Contains('@') || request.Password.Length < 10)
        return Results.BadRequest(new { error = "Informe um e-mail válido e senha com pelo menos 10 caracteres." });
    var email = request.Email.Trim().ToLowerInvariant();
    if (await db.Users.AnyAsync(x => x.Email == email)) return Results.Conflict(new { error = "E-mail já cadastrado." });
    var user = new AppUser { Email = email, PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password) };
    db.Users.Add(user); await db.SaveChangesAsync();
    return Results.Created("/auth/login", new { user.Id, user.Email });
});
app.MapPost("/auth/login", async (LoginRequest request, AppDbContext db, IConfiguration config, SymmetricSecurityKey signingKey) =>
{
    var user = await db.Users.SingleOrDefaultAsync(x => x.Email == request.Email.Trim().ToLowerInvariant());
    if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash)) return Results.Unauthorized();
    var claims = new[] { new Claim("user_id", user.Id.ToString()), new Claim(JwtRegisteredClaimNames.Email, user.Email) };
    var token = new JwtSecurityToken(config["Jwt:Issuer"], config["Jwt:Audience"], claims, expires: DateTime.UtcNow.AddHours(8), signingCredentials: new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256));
    return Results.Ok(new { access_token = new JwtSecurityTokenHandler().WriteToken(token), expires_in = 28800 });
});
app.MapPost("/videos", async (HttpRequest request, ClaimsPrincipal principal, AppDbContext db, IConfiguration config) =>
{
    var form = await request.ReadFormAsync(); var file = form.Files.GetFile("video");
    if (file is null || file.Length == 0) return Results.BadRequest(new { error = "Envie um arquivo no campo 'video'." });
    var allowed = new[] { ".mp4", ".avi", ".mov", ".mkv", ".wmv", ".flv", ".webm" };
    var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
    if (!allowed.Contains(ext)) return Results.BadRequest(new { error = "Formato de vídeo não suportado." });
    var limit = config.GetValue<long>("Uploads:MaxBytes", 524288000);
    if (file.Length > limit) return Results.BadRequest(new { error = "Vídeo excede o limite de tamanho." });
    var id = Guid.NewGuid(); var dir = config["Storage:Uploads"] ?? "/data/uploads";
    Directory.CreateDirectory(dir); var path = Path.Combine(dir, $"{id:N}{ext}");
    await using (var stream = File.Create(path)) await file.CopyToAsync(stream);
    var job = new VideoJob { Id = id, UserId = Guid.Parse(principal.FindFirstValue("user_id")!), OriginalName = Path.GetFileName(file.FileName), InputPath = path, Status = JobStatus.Queued };
    db.Jobs.Add(job); await db.SaveChangesAsync();
    return Results.Accepted($"/videos/{id}", new { job.Id, status = "queued" });
}).RequireAuthorization().DisableAntiforgery();
app.MapGet("/videos", async (ClaimsPrincipal principal, AppDbContext db) =>
    Results.Ok(await db.Jobs.Where(x => x.UserId == Guid.Parse(principal.FindFirstValue("user_id")!)).OrderByDescending(x => x.CreatedAt).Select(x => new { x.Id, x.OriginalName, status = x.Status.ToString().ToLower(), x.CreatedAt, x.CompletedAt, x.Error }).ToListAsync())).RequireAuthorization();
app.MapGet("/videos/{id:guid}", async (Guid id, ClaimsPrincipal principal, AppDbContext db) =>
{
    var job = await db.Jobs.SingleOrDefaultAsync(x => x.Id == id && x.UserId == Guid.Parse(principal.FindFirstValue("user_id")!));
    return job is null ? Results.NotFound() : Results.Ok(new { job.Id, job.OriginalName, status = job.Status.ToString().ToLower(), job.CreatedAt, job.CompletedAt, job.Error });
}).RequireAuthorization();
app.MapGet("/videos/{id:guid}/download", async (Guid id, ClaimsPrincipal principal, AppDbContext db) =>
{
    var job = await db.Jobs.SingleOrDefaultAsync(x => x.Id == id && x.UserId == Guid.Parse(principal.FindFirstValue("user_id")!));
    if (job?.Status != JobStatus.Completed || job.OutputPath is null || !File.Exists(job.OutputPath)) return Results.NotFound();
    return Results.File(job.OutputPath, "application/zip", $"frames-{id:N}.zip");
}).RequireAuthorization();
app.Run();

public partial class Program;
