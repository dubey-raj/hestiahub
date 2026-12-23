using System.Net;
using System.Net.Mail;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SmartSociety.Application.Infrastructure;
using SmartSociety.Application.Notifications;
using SmartSociety.Domain.Notifications;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Infrastructure.Notifications;

public sealed class EmailSender(
    SocietyDbContext db, IConfiguration configuration, IClock clock)
    : IEmailNotificationSender
{
    public async Task SendAsync(
        Guid societyId, Guid notificationId, string recipientUserId, string eventType,
        NotificationEmailContent content, CancellationToken cancellationToken)
    {
        var prefix = $"Notifications:Email:Societies:{societyId:D}";
        var senderEmail = configuration[$"{prefix}:SenderEmail"]?.Trim();
        var appPassword = configuration[$"{prefix}:AppPassword"];
        var senderName = configuration[$"{prefix}:SenderName"]?.Trim();
        if (string.IsNullOrWhiteSpace(senderEmail) && string.IsNullOrWhiteSpace(appPassword))
            return;
        if (string.IsNullOrWhiteSpace(senderEmail) || string.IsNullOrWhiteSpace(appPassword))
        {
            StageFailure(
                societyId, notificationId, recipientUserId, eventType,
                "Email configuration is incomplete. SenderEmail and AppPassword are required.");
            return;
        }

        var recipientEmail = await db.Users.AsNoTracking()
            .Where(item => item.Id == recipientUserId)
            .Select(item => item.Email)
            .SingleOrDefaultAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(recipientEmail))
        {
            StageFailure(
                societyId, notificationId, recipientUserId, eventType,
                "The recipient has no email address.");
            return;
        }

        try
        {
            var host = configuration["Notifications:Email:Host"]?.Trim() ?? "smtp.gmail.com";
            var port = configuration.GetValue("Notifications:Email:Port", 587);
            var enableSsl = configuration.GetValue("Notifications:Email:EnableSsl", true);
            if (!string.Equals(host, "smtp.gmail.com", StringComparison.OrdinalIgnoreCase) ||
                port != 587 || !enableSsl)
            {
                StageFailure(
                    societyId, notificationId, recipientUserId, eventType,
                    "Email delivery requires Gmail SMTP with TLS.");
                return;
            }
            using var mail = new MailMessage
            {
                From = string.IsNullOrWhiteSpace(senderName)
                    ? new MailAddress(senderEmail)
                    : new MailAddress(senderEmail, senderName),
                Subject = content.Subject,
                Body = content.Body,
                IsBodyHtml = false,
                SubjectEncoding = Encoding.UTF8,
                BodyEncoding = Encoding.UTF8
            };
            mail.To.Add(new MailAddress(recipientEmail));
            foreach (var attachment in content.Attachments)
            {
                mail.Attachments.Add(new Attachment(
                    new MemoryStream(attachment.Content, writable: false),
                    attachment.FileName, attachment.ContentType));
            }
            using var smtp = new SmtpClient(host, port)
            {
                EnableSsl = true,
                UseDefaultCredentials = false,
                Credentials = new NetworkCredential(senderEmail, appPassword),
                DeliveryMethod = SmtpDeliveryMethod.Network,
                Timeout = 15_000
            };
            await smtp.SendMailAsync(mail, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (SmtpException)
        {
            StageFailure(
                societyId, notificationId, recipientUserId, eventType,
                "Gmail rejected or could not deliver the email.");
        }
        catch (FormatException)
        {
            StageFailure(
                societyId, notificationId, recipientUserId, eventType,
                "An email address is invalid.");
        }
        catch (InvalidOperationException)
        {
            StageFailure(
                societyId, notificationId, recipientUserId, eventType,
                "Email delivery could not be completed.");
        }
    }

    private void StageFailure(
        Guid societyId, Guid notificationId, string recipientUserId, string eventType, string reason)
    {
        db.NotificationDeliveryFailures.Add(new NotificationDeliveryFailure
        {
            Id = Guid.NewGuid(),
            SocietyId = societyId,
            NotificationId = notificationId,
            RecipientUserId = recipientUserId,
            EventType = eventType,
            Reason = reason,
            OccurredAt = clock.UtcNow
        });
    }
}
