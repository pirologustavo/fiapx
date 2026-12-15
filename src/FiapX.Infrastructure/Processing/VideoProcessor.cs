using System.Diagnostics;
using System.IO.Compression;
using FiapX.Application.Abstractions;

namespace FiapX.Infrastructure.Processing;

public sealed class VideoProcessor : IVideoProcessor
{
    public async Task ProcessAsync(string input, string zipPath, CancellationToken cancellationToken)
    {
        var temp = Path.Combine(Path.GetTempPath(), "fiapx-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            var start = new ProcessStartInfo("ffmpeg") { RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false };
            foreach (var arg in new[] { "-i", input, "-vf", "fps=1", "-y", Path.Combine(temp, "frame_%04d.png") }) start.ArgumentList.Add(arg);
            using var process = Process.Start(start) ?? throw new InvalidOperationException("Não foi possível iniciar o FFmpeg.");
            var stderr = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
            var error = await stderr;
            if (process.ExitCode != 0) throw new InvalidOperationException("FFmpeg: " + error[..Math.Min(error.Length, 1000)]);
            var frames = Directory.GetFiles(temp, "*.png");
            if (frames.Length == 0) throw new InvalidOperationException("Nenhum frame foi extraído.");
            await using var output = File.Create(zipPath);
            using var archive = new ZipArchive(output, ZipArchiveMode.Create);
            foreach (var frame in frames) archive.CreateEntryFromFile(frame, Path.GetFileName(frame), CompressionLevel.Fastest);
        }
        finally { Directory.Delete(temp, true); }
    }
}
