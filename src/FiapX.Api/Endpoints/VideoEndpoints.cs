using System.Security.Claims;
using FiapX.Domain.Videos;
using FiapX.Application.Services;

namespace FiapX.Api.Endpoints;

public static class VideoEndpoints
{
    public static IEndpointRouteBuilder MapVideoEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/videos", async (HttpRequest request, ClaimsPrincipal principal, VideoJobService videos, CancellationToken cancellationToken) =>
        {
            var form = await request.ReadFormAsync();
            var file = form.Files.GetFile("video");
            if (file is null || file.Length == 0) return Results.BadRequest(new { error = "Envie um arquivo no campo 'video'." });
            await using var stream = file.OpenReadStream();
            var result = await videos.EnqueueAsync(Guid.Parse(principal.FindFirstValue("user_id")!), file.FileName, file.Length, stream, cancellationToken);
            if (!result.Success) return Results.BadRequest(new { error = result.Error });
            return Results.Accepted($"/videos/{result.Job!.Id}", new { result.Job.Id, status = "queued" });
        }).RequireAuthorization().DisableAntiforgery();

        endpoints.MapGet("/videos", async (ClaimsPrincipal principal, VideoJobService videos, CancellationToken cancellationToken) =>
            Results.Ok((await videos.ListAsync(Guid.Parse(principal.FindFirstValue("user_id")!), cancellationToken))
                .Select(x => new { x.Id, x.OriginalName, status = x.Status.ToString().ToLower(), x.CreatedAt, x.CompletedAt, x.Error }))).RequireAuthorization();

        endpoints.MapGet("/videos/{id:guid}", async (Guid id, ClaimsPrincipal principal, VideoJobService videos, CancellationToken cancellationToken) =>
        {
            var job = await videos.FindAsync(id, Guid.Parse(principal.FindFirstValue("user_id")!), cancellationToken);
            return job is null ? Results.NotFound() : Results.Ok(new { job.Id, job.OriginalName, status = job.Status.ToString().ToLower(), job.CreatedAt, job.CompletedAt, job.Error });
        }).RequireAuthorization();

        endpoints.MapGet("/videos/{id:guid}/download", async (Guid id, ClaimsPrincipal principal, VideoJobService videos, CancellationToken cancellationToken) =>
        {
            var job = await videos.FindAsync(id, Guid.Parse(principal.FindFirstValue("user_id")!), cancellationToken);
            if (job?.Status != JobStatus.Completed || job.OutputPath is null || !File.Exists(job.OutputPath)) return Results.NotFound();
            return Results.File(job.OutputPath, "application/zip", $"frames-{id:N}.zip");
        }).RequireAuthorization();

        return endpoints;
    }
}
