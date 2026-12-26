using System;
using System.Net.Http;
using Dapper;
using SmartSociety.Application.Billing;
using SmartSociety.Application.Documents;
using SmartSociety.Application.Finance;
using SmartSociety.Application.Infrastructure;
using SmartSociety.Application.Identity;
using SmartSociety.Application.Notifications;
using SmartSociety.Application.Payments;
using SmartSociety.Application.Reports;
using SmartSociety.Application.Residents;
using SmartSociety.Application.Security;
using SmartSociety.Application.Societies;
using SmartSocietynet48.Api.Configuration;
using SmartSocietynet48.Infrastructure.Billing;
using SmartSocietynet48.Infrastructure.Documents;
using SmartSocietynet48.Infrastructure.Finance;
using SmartSocietynet48.Infrastructure.Identity;
using SmartSocietynet48.Infrastructure.Notifications;
using SmartSocietynet48.Infrastructure.Payments;
using SmartSocietynet48.Infrastructure.Persistence;
using SmartSocietynet48.Infrastructure.Reports;
using SmartSocietynet48.Infrastructure.Residents;
using SmartSocietynet48.Infrastructure.Security;
using SmartSocietynet48.Infrastructure.Societies;

namespace SmartSocietynet48.Api.Infrastructure
{
    public sealed class RequestServices : IDisposable
    {
        public const string PropertyName = "SmartSociety.RequestServices";
        private bool _disposed;

        public RequestServices(CompatibilitySettings settings)
        {
            if (settings == null)
                throw new ArgumentNullException(nameof(settings));
            Settings = settings;
            SqlMapper.AddTypeHandler(new CivilDateTypeHandler());
            Database = new DatabaseScope(settings.ConnectionString);
            Clock = new CompatibilityClock();
            Audit = new DatabaseAuditWriter(Database);
            SocietyWorkflows = new SocietyWorkflows(Clock);
            ResidentWorkflows = new ResidentWorkflows();
            AccountWorkflows = new AccountWorkflows();
            HouseholdWorkflows = new HouseholdWorkflows();
            DocumentWorkflows = new DocumentWorkflows();
            BillingWorkflows = new BillingWorkflows();
            PaymentWorkflows = new PaymentWorkflows();
            ReportWorkflows = new ReportWorkflows();
            NotificationWorkflows = new NotificationWorkflows(Clock);

            Identity = new IdentityStore(Database);
            Sessions = new RefreshSessionStore(Database);
            Access = new SocietyAccessReader(Database, SocietyWorkflows);
            Authorization = new SocietyAuthorization(Access, new[] { Access });
            Societies = new SocietyStore(
                Database, Audit, Clock, SocietyWorkflows);
            Residents = new ResidentStore(
                Database, Audit, Clock, ResidentWorkflows, AccountWorkflows,
                HouseholdWorkflows);
            Documents = new DocumentStore(
                Database, Audit, Clock, DocumentWorkflows, settings.DocumentRoot);
            Billing = new BillingStore(
                Database, Audit, Clock, BillingWorkflows, settings.UpiRecipientVpa);
            Payments = new PaymentStore(
                Database, Audit, Clock, PaymentWorkflows, Billing, Billing);
            Billing.SetAdvanceAllocator(Payments);
            Reports = new ReportStore(
                Database, Clock, ReportWorkflows, Billing);
            Email = new EmailNotificationSender(settings.Smtp, Database);
            Notifications = new NotificationStore(
                Database, Clock, NotificationWorkflows, Email);
            FinancialNotifications = new FinancialNotifications(
                Database, Notifications, Email);
            Financial = new FinancialTransactionAdapter(Database);
            Financial.SetWorkflow(new FinancialTransactionWorkflow(
                Financial, Audit, Clock));
        }

        public CompatibilitySettings Settings { get; private set; }
        public DatabaseScope Database { get; private set; }
        public IClock Clock { get; private set; }
        public SmartSociety.Application.Auditing.IAuditWriter Audit { get; private set; }
        public SocietyWorkflows SocietyWorkflows { get; private set; }
        public ResidentWorkflows ResidentWorkflows { get; private set; }
        public AccountWorkflows AccountWorkflows { get; private set; }
        public HouseholdWorkflows HouseholdWorkflows { get; private set; }
        public DocumentWorkflows DocumentWorkflows { get; private set; }
        public BillingWorkflows BillingWorkflows { get; private set; }
        public PaymentWorkflows PaymentWorkflows { get; private set; }
        public ReportWorkflows ReportWorkflows { get; private set; }
        public NotificationWorkflows NotificationWorkflows { get; private set; }
        public IdentityStore Identity { get; private set; }
        public RefreshSessionStore Sessions { get; private set; }
        public SocietyAccessReader Access { get; private set; }
        public SocietyAuthorization Authorization { get; private set; }
        public SocietyStore Societies { get; private set; }
        public ResidentStore Residents { get; private set; }
        public DocumentStore Documents { get; private set; }
        public BillingStore Billing { get; private set; }
        public PaymentStore Payments { get; private set; }
        public ReportStore Reports { get; private set; }
        public EmailNotificationSender Email { get; private set; }
        public NotificationStore Notifications { get; private set; }
        public FinancialNotifications FinancialNotifications { get; private set; }
        public FinancialTransactionAdapter Financial { get; private set; }

        public static RequestServices From(HttpRequestMessage request)
        {
            object services;
            if (request == null || !request.Properties.TryGetValue(
                    PropertyName, out services) ||
                services == null)
                throw new InvalidOperationException(
                    "The request service scope is not available.");
            return (RequestServices)services;
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            Database.Dispose();
        }
    }
}
