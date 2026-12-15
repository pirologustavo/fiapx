using System.Net;
using System.Net.Mail;
using FiapX.Application.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace FiapX.Infrastructure.Notifications;

public sealed class FailureNotifier(IConfiguration config, ILogger<FailureNotifier> logger) : IFailureNotifier
{
    public async Task NotifyAsync(string email, Guid jobId, CancellationToken cancellationToken)
    {
        var host = config["Smtp:Host"];
        if (string.IsNullOrWhiteSpace(host))
        {
            logger.LogInformation("SMTP não configurado; falha do job {JobId} pode ser consultada em GET /videos", jobId);
            return;
        }

        using var client = new SmtpClient(host, config.GetValue("Smtp:Port", 1025)) { EnableSsl = config.GetValue("Smtp:EnableSsl", false) };
        var username = config["Smtp:Username"];
        if (!string.IsNullOrEmpty(username)) client.Credentials = new NetworkCredential(username, config["Smtp:Password"]);
        using var message = new MailMessage(config["Smtp:From"] ?? "fiapx@localhost", email, "FIAP X: falha no processamento", $"Não foi possível processar o vídeo {jobId}. Consulte o status na aplicação.");
        await client.SendMailAsync(message, cancellationToken);
    }
}
