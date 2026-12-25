using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Threading;
using System.Threading.Tasks;
using SmartSociety.Application.Infrastructure;
using SmartSociety.Application.Notifications;
using SmartSociety.Application.Stores;
using SmartSociety.Domain.Notifications;
using SmartSocietynet48.Infrastructure.Persistence;

namespace SmartSocietynet48.Infrastructure.Notifications
{
    public sealed class NotificationStore : INotificationStore, INotificationService
    {
        private readonly DatabaseScope _database;
        private readonly IClock _clock;
        private readonly NotificationWorkflows _workflows;
        private readonly IEmailNotificationSender _email;

        public NotificationStore(
            DatabaseScope database, IClock clock, NotificationWorkflows workflows,
            IEmailNotificationSender email)
        {
            _database = database ?? throw new ArgumentNullException(nameof(database));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _workflows = workflows ?? throw new ArgumentNullException(nameof(workflows));
            _email = email ?? throw new ArgumentNullException(nameof(email));
        }

        public async Task<NotificationPage> ListForUserAsync(
            string recipientUserId, int page, int pageSize,
            CancellationToken cancellationToken)
        {
            _workflows.ValidateList(recipientUserId, page, pageSize);
            var rows = await _database.QueryAsync<NotificationRecord>(
                @"SELECT ""Id"", ""SocietyId"", ""EventType"", ""RelatedInvoiceId"",
                         ""Title"", ""Message"", ""DeliveryState"", ""CreatedAt"", ""ReadAt""
                  FROM ""Notifications""
                  WHERE ""RecipientUserId"" = @RecipientUserId
                  ORDER BY ""CreatedAt"" DESC, ""Id""
                  OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY",
                new
                {
                    RecipientUserId = Guid.Parse(recipientUserId),
                    Offset = ((page - 1) * pageSize),
                    PageSize = pageSize
                }, cancellationToken);
            var total = await _database.ExecuteScalarAsync<int>(
                @"SELECT COUNT(*) FROM ""Notifications""
                  WHERE ""RecipientUserId"" = @RecipientUserId",
                new { RecipientUserId = Guid.Parse(recipientUserId) }, cancellationToken);
            var unread = await _database.ExecuteScalarAsync<int>(
                @"SELECT COUNT(*) FROM ""Notifications""
                  WHERE ""RecipientUserId"" = @RecipientUserId AND ""ReadAt"" IS NULL",
                new { RecipientUserId = Guid.Parse(recipientUserId) }, cancellationToken);
            return new NotificationPage(rows, page, pageSize, total, unread);
        }

        public async Task<bool> MarkAsReadAsync(
            string recipientUserId, Guid notificationId,
            CancellationToken cancellationToken)
        {
            _workflows.ValidateTransition(recipientUserId, notificationId);
            var updated = await _database.ExecuteAsync(
                @"UPDATE ""Notifications""
                  SET ""ReadAt"" = @ReadAt, ""DeliveryState"" = 'Read'
                  WHERE ""Id"" = @NotificationId
                    AND ""RecipientUserId"" = @RecipientUserId
                    AND ""ReadAt"" IS NULL",
                new
                {
                    ReadAt = _clock.UtcNow,
                    NotificationId = notificationId,
                    RecipientUserId = Guid.Parse(recipientUserId)
                }, cancellationToken);
            return updated == 1;
        }

        public async Task<bool> DeleteReadAsync(
            string recipientUserId, Guid notificationId,
            CancellationToken cancellationToken)
        {
            _workflows.ValidateTransition(recipientUserId, notificationId);
            var deleted = await _database.ExecuteAsync(
                @"DELETE FROM ""Notifications""
                  WHERE ""Id"" = @NotificationId
                    AND ""RecipientUserId"" = @RecipientUserId
                    AND ""ReadAt"" IS NOT NULL",
                new
                {
                    NotificationId = notificationId,
                    RecipientUserId = Guid.Parse(recipientUserId)
                }, cancellationToken);
            return deleted == 1;
        }

        public Task AddAsync(
            Notification notification, CancellationToken cancellationToken)
        {
            return _database.ExecuteAsync(
                @"INSERT INTO ""Notifications""
                  (""Id"", ""SocietyId"", ""RecipientUserId"", ""EventType"",
                   ""RelatedInvoiceId"", ""RelatedPaymentId"", ""Title"", ""Message"",
                   ""Channel"", ""DeliveryState"", ""CreatedAt"", ""ReadAt"")
                  VALUES (@Id, @SocietyId, @RecipientUserId, @EventType,
                          @RelatedInvoiceId, @RelatedPaymentId, @Title, @Message,
                          @Channel, @DeliveryState, @CreatedAt, @ReadAt)",
                new
                {
                    notification.Id,
                    notification.SocietyId,
                    RecipientUserId = Guid.Parse(notification.RecipientUserId),
                    notification.EventType,
                    notification.RelatedInvoiceId,
                    notification.RelatedPaymentId,
                    notification.Title,
                    notification.Message,
                    Channel = notification.Channel.ToString(),
                    DeliveryState = notification.DeliveryState.ToString(),
                    notification.CreatedAt,
                    notification.ReadAt
                }, cancellationToken);
        }

        public Task RecordDeliveryFailureAsync(
            NotificationDeliveryFailure failure, CancellationToken cancellationToken)
        {
            return _database.ExecuteAsync(
                @"INSERT INTO ""NotificationDeliveryFailures""
                  (""Id"", ""SocietyId"", ""NotificationId"", ""RecipientUserId"",
                   ""EventType"", ""Reason"", ""OccurredAt"")
                  VALUES (@Id, @SocietyId, @NotificationId, @RecipientUserId,
                          @EventType, @Reason, @OccurredAt)",
                new
                {
                    failure.Id,
                    failure.SocietyId,
                    failure.NotificationId,
                    RecipientUserId = Guid.Parse(failure.RecipientUserId),
                    failure.EventType,
                    failure.Reason,
                    failure.OccurredAt
                }, cancellationToken);
        }

        public Task<bool> MarkAsReadForUserAsync(
            string recipientUserId, Guid notificationId,
            CancellationToken cancellationToken)
        {
            return MarkAsReadAsync(
                recipientUserId, notificationId, cancellationToken);
        }

        public Task<int> MarkAllAsReadForUserAsync(
            string recipientUserId, CancellationToken cancellationToken)
        {
            _workflows.ValidateRecipient(recipientUserId);
            return _database.ExecuteAsync(
                @"UPDATE ""Notifications""
                  SET ""ReadAt"" = @ReadAt, ""DeliveryState"" = 'Read'
                  WHERE ""RecipientUserId"" = @RecipientUserId AND ""ReadAt"" IS NULL",
                new
                {
                    RecipientUserId = Guid.Parse(recipientUserId),
                    ReadAt = _clock.UtcNow
                }, cancellationToken);
        }

        public Task<bool> DeleteReadForUserAsync(
            string recipientUserId, Guid notificationId,
            CancellationToken cancellationToken)
        {
            return DeleteReadAsync(
                recipientUserId, notificationId, cancellationToken);
        }

        public async Task DeliverInAppAsync(
            Guid societyId, IReadOnlyList<string> recipientUserIds,
            string eventType, Guid? relatedInvoiceId, Guid? relatedPaymentId,
            string title, string message,
            IReadOnlyDictionary<string, NotificationEmailContent>
                emailContentByRecipient,
            CancellationToken cancellationToken)
        {
            _workflows.ValidateDelivery(
                recipientUserIds, emailContentByRecipient, eventType, title, message);
            var notifications = _workflows.CreateInApp(
                societyId, recipientUserIds, eventType, relatedInvoiceId,
                relatedPaymentId, title, message);
            foreach (var notification in notifications)
            {
                await AddAsync(notification, cancellationToken);
                NotificationEmailContent email;
                if (emailContentByRecipient.TryGetValue(
                        notification.RecipientUserId, out email) && email != null)
                {
                    await _email.SendAsync(
                        societyId, notification.Id, notification.RecipientUserId,
                        eventType, email, cancellationToken);
                }
            }
        }

        public async Task<EmailDeliveryFailurePage> ListEmailFailuresAsync(
            Guid societyId, int page, int pageSize,
            CancellationToken cancellationToken)
        {
            _workflows.ValidatePage(page, pageSize);
            var rows = await _database.QueryAsync<EmailDeliveryFailureRecord>(
                @"SELECT ""Id"", ""NotificationId"", LOWER(CONVERT(nvarchar(36), ""RecipientUserId"")) AS ""RecipientUserId"",
                         ""EventType"", ""Reason"", ""OccurredAt""
                  FROM ""NotificationDeliveryFailures""
                  WHERE ""SocietyId"" = @SocietyId
                  ORDER BY ""OccurredAt"" DESC, ""Id""
                  OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY",
                new
                {
                    SocietyId = societyId,
                    Offset = (page - 1) * pageSize,
                    PageSize = pageSize
                }, cancellationToken);
            var total = await _database.ExecuteScalarAsync<int>(
                @"SELECT COUNT(*) FROM ""NotificationDeliveryFailures""
                  WHERE ""SocietyId"" = @SocietyId",
                new { SocietyId = societyId }, cancellationToken);
            return new EmailDeliveryFailurePage(rows, page, pageSize, total);
        }
    }

    public sealed class SmtpSettings
    {
        public string Host { get; set; }
        public int Port { get; set; }
        public bool EnableSsl { get; set; }
        public string UserName { get; set; }
        public string Password { get; set; }
        public string FromAddress { get; set; }
    }

    public sealed class EmailNotificationSender : IEmailNotificationSender
    {
        private readonly SmtpSettings _settings;
        private readonly DatabaseScope _database;

        public EmailNotificationSender(
            SmtpSettings settings, DatabaseScope database)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _database = database ?? throw new ArgumentNullException(nameof(database));
        }

        public async Task SendAsync(
            Guid societyId, Guid notificationId, string recipientUserId,
            string eventType, NotificationEmailContent content,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(_settings.Host) ||
                string.IsNullOrWhiteSpace(_settings.FromAddress))
                return;
            var address = await ResolveRecipientAsync(
                recipientUserId, cancellationToken);
            if (string.IsNullOrWhiteSpace(address))
                return;
            try
            {
                await SendToAddressAsync(address, content, cancellationToken);
            }
            catch (SmtpException exception)
            {
                await _database.ExecuteAsync(
                    @"INSERT INTO ""NotificationDeliveryFailures""
                      (""Id"", ""SocietyId"", ""NotificationId"", ""RecipientUserId"",
                       ""EventType"", ""Reason"", ""OccurredAt"")
                      VALUES (@Id, @SocietyId, @NotificationId, @RecipientUserId,
                              @EventType, @Reason, @OccurredAt)",
                    new
                    {
                        Id = Guid.NewGuid(),
                        SocietyId = societyId,
                        NotificationId = notificationId,
                        RecipientUserId = Guid.Parse(recipientUserId),
                        EventType = eventType,
                        Reason = exception.StatusCode.ToString(),
                        OccurredAt = DateTimeOffset.UtcNow
                    }, cancellationToken);
            }
        }

        public async Task SendToAddressAsync(
            string address, NotificationEmailContent content,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(address))
            {
                Trace.TraceWarning("SMTP dispatch skipped because recipient address is empty.");
                return;
            }
            if (string.IsNullOrWhiteSpace(_settings.Host) ||
                string.IsNullOrWhiteSpace(_settings.FromAddress))
            {
                Trace.TraceWarning("SMTP dispatch skipped because host or sender address is empty.");
                return;
            }
            Trace.TraceInformation(
                "SMTP dispatch entered; host={0}; port={1}; ssl={2}; recipient={3}.",
                _settings.Host, _settings.Port, _settings.EnableSsl, address);
            using (var message = new MailMessage())
            {
                message.From = new MailAddress(_settings.FromAddress);
                message.To.Add(new MailAddress(address));
                message.Subject = content.Subject;
                message.Body = content.Body;
                message.IsBodyHtml = false;
                foreach (var attachment in content.Attachments)
                    message.Attachments.Add(new Attachment(
                        new System.IO.MemoryStream(attachment.Content, false),
                        attachment.FileName, attachment.ContentType));
                using (var client = new SmtpClient(_settings.Host, _settings.Port)
                {
                    EnableSsl = _settings.EnableSsl,
                    UseDefaultCredentials = false,
                    DeliveryMethod = SmtpDeliveryMethod.Network
                })
                {
                    if (!string.IsNullOrWhiteSpace(_settings.UserName))
                        client.Credentials = new NetworkCredential(
                            _settings.UserName, _settings.Password);
                    cancellationToken.ThrowIfCancellationRequested();
                    await client.SendMailAsync(message);
                }
            }
            Trace.TraceInformation(
                "SMTP dispatch completed; recipient={0}.", address);
        }

        private Task<string> ResolveRecipientAsync(
            string recipientUserId, CancellationToken cancellationToken)
        {
            return _database.ExecuteScalarAsync<string>(
                @"SELECT TOP (1) COALESCE(r.""Email"", u.""Email"")
                  FROM ""AspNetUsers"" u
                  LEFT JOIN ""Residents"" r ON LOWER(CONVERT(nvarchar(36), r.""UserId"")) =
                    LOWER(CONVERT(nvarchar(36), u.""Id""))
                    AND r.""Status"" = 'Active'
                  WHERE u.""Id"" = @UserId
                    AND (r.""Email"" IS NOT NULL OR u.""Email"" IS NOT NULL)",
                new { UserId = Guid.Parse(recipientUserId) }, cancellationToken);
        }
    }
}
