using System.Security.Claims;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Microsoft.Data.SqlClient;
using SmartSociety.Api.Auth;
using SmartSociety.Api.Logging;
using SmartSociety.Api.Middleware;
using SmartSociety.Api.Societies;
using SmartSociety.Api.OpenApi;
using SmartSociety.Api.Residents;
using SmartSociety.Application.Residents;
using SmartSociety.Application.Documents;
using SmartSociety.Infrastructure.Residents;
using SmartSociety.Infrastructure.Documents;
using SmartSociety.Application.Auditing;
using SmartSociety.Application.Infrastructure;
using SmartSociety.Application.Security;
using SmartSociety.Domain.Auditing;
using SmartSociety.Infrastructure.Persistence;
using SmartSociety.Infrastructure;
using SmartSociety.Infrastructure.Auditing;
using SmartSociety.Infrastructure.Security;
using SmartSociety.Infrastructure.Finance;
using SmartSociety.Application.Finance;
using SmartSociety.Application.Societies;
using SmartSociety.Infrastructure.Societies;
using SmartSociety.Api.Billing;
using SmartSociety.Application.Billing;
using SmartSociety.Application.Notifications;
using SmartSociety.Infrastructure.Billing;
using SmartSociety.Infrastructure.Notifications;
using SmartSociety.Api.Payments;
using SmartSociety.Application.Payments;
using SmartSociety.Infrastructure.Payments;
using SmartSociety.Application.Reports;
using SmartSociety.Infrastructure.Reports;
using SmartSociety.Api.Reports;
using SmartSociety.Api.Serialization;

const string provisionArgument = "--provision-first-platform-admin";
var provisionFirstAdmin = args.Contains(provisionArgument, StringComparer.Ordinal);
if (provisionFirstAdmin && args.Length != 1)
{
    throw new InvalidOperationException("The initial provisioning command cannot be combined with other arguments.");
}

var builder = WebApplication.CreateBuilder(provisionFirstAdmin ? [] : args);
builder.Configuration["Application:ContentRoot"] = builder.Environment.ContentRootPath;
builder.Logging.ClearProviders();
builder.Logging.AddProvider(new PrivacySafeLoggerProvider(builder.Environment.IsDevelopment()));
builder.Services.ConfigureHttpJsonOptions(options => JsonOptions.Configure(options.SerializerOptions));

var connectionString = builder.Configuration.GetConnectionString("Society");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "The Society database connection string must be provided through secure configuration.");
}
var databaseSettings = new SqlConnectionStringBuilder(connectionString);
if (databaseSettings.IntegratedSecurity ||
    string.IsNullOrWhiteSpace(databaseSettings.UserID) ||
    string.IsNullOrWhiteSpace(databaseSettings.Password) ||
    string.IsNullOrWhiteSpace(databaseSettings.InitialCatalog) ||
    string.IsNullOrWhiteSpace(databaseSettings.DataSource))
{
    throw new InvalidOperationException("A SQL Server database and SQL login credentials are required.");
}
if (!SqlServerHost.IsLocal(databaseSettings.DataSource) &&
    (!(bool)databaseSettings.Encrypt || databaseSettings.TrustServerCertificate))
{
    throw new InvalidOperationException("Remote SQL Server connections require encryption and a validated certificate.");
}

builder.Services.AddDbContext<SocietyDbContext>(options =>
    options.UseSqlServer(connectionString, sqlServer =>
    {
        sqlServer.MigrationsAssembly(typeof(SocietyDbContext).Assembly.GetName().Name);
        sqlServer.MigrationsHistoryTable("__HestiaHubMigrationsHistory", "dbo");
    }));

var issuer = builder.Configuration["Authentication:Issuer"];
var audience = builder.Configuration["Authentication:Audience"];
var signingKey = builder.Configuration["Authentication:SigningKey"];
var allowedOrigins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>() ?? [];
var enableEndpoints = builder.Configuration.GetValue<bool>("Authentication:EnableEndpoints");
var enableUnverifiedEndpoints = builder.Configuration.GetValue<bool>("Authentication:EnableUnverifiedEndpoints");
var enableSwagger = builder.Configuration.GetValue<bool?>("Swagger:Enabled") ??
    builder.Environment.IsDevelopment();
if (enableUnverifiedEndpoints && !builder.Environment.IsDevelopment())
{
    throw new InvalidOperationException("The unverified authentication option is limited to development.");
}

if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience) ||
    string.IsNullOrWhiteSpace(signingKey) || Encoding.UTF8.GetByteCount(signingKey) < 32)
{
    throw new InvalidOperationException(
        "Authentication issuer, audience, and a signing key of at least 32 UTF-8 bytes are required.");
}

if (allowedOrigins.Length == 0 || allowedOrigins.Any(origin =>
        !Uri.TryCreate(origin, UriKind.Absolute, out var uri) ||
        uri.Scheme != Uri.UriSchemeHttps ||
        !string.IsNullOrEmpty(uri.UserInfo) || uri.AbsolutePath != "/" ||
        !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment) ||
        !string.Equals(origin, uri.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase)))
{
    throw new InvalidOperationException("At least one valid permitted browser origin must be configured.");
}

if (enableEndpoints && !builder.Environment.IsDevelopment())
{
    var allowedHosts = builder.Configuration["AllowedHosts"];
    var hosts = allowedHosts?.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
    if (hosts.Length == 0 || hosts.Any(host => host.Contains('*')))
    {
        throw new InvalidOperationException("Production requires explicit allowed hosts.");
    }

    try
    {
        if (Convert.FromBase64String(signingKey).Length < 32)
        {
            throw new InvalidOperationException("The production signing key must contain at least 32 random bytes.");
        }
    }
    catch (FormatException exception)
    {
        throw new InvalidOperationException("The production signing key must be base64-encoded.", exception);
    }

    var keyDirectory = builder.Configuration["DataProtection:KeyDirectory"];
    var certificatePath = builder.Configuration["DataProtection:CertificatePath"];
    var certificatePassword = builder.Configuration["DataProtection:CertificatePassword"];
    if (string.IsNullOrWhiteSpace(keyDirectory) || !Path.IsPathFullyQualified(keyDirectory) ||
        !Directory.Exists(keyDirectory) || string.IsNullOrWhiteSpace(certificatePath) ||
        !Path.IsPathFullyQualified(certificatePath) || !File.Exists(certificatePath) ||
        string.IsNullOrWhiteSpace(certificatePassword))
    {
        throw new InvalidOperationException("Production requires a persistent key directory and protected certificate.");
    }

    var certificate = X509CertificateLoader.LoadPkcs12FromFile(certificatePath, certificatePassword);
    if (!certificate.HasPrivateKey ||
        DateTime.UtcNow < certificate.NotBefore.ToUniversalTime() ||
        DateTime.UtcNow > certificate.NotAfter.ToUniversalTime())
    {
        certificate.Dispose();
        throw new InvalidOperationException("The data-protection certificate must have a valid private key.");
    }

    builder.Services.AddDataProtection()
        .SetApplicationName("SmartSociety")
        .PersistKeysToFileSystem(new DirectoryInfo(keyDirectory))
        .ProtectKeysWithCertificate(certificate);

    if (!provisionFirstAdmin)
    {
        DocumentStore.ValidateConfiguration(builder.Configuration);
    }
}

builder.Services.AddIdentityCore<IdentityUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Lockout.AllowedForNewUsers = true;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<SocietyDbContext>()
    .AddUserStore<ExactIdentityUserStore>()
    .AddRoleStore<ExactIdentityRoleStore>()
    .AddSignInManager();

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
});
builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = context =>
        context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier);
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 120,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
    options.OnRejected = (context, _) =>
    {
        var logger = context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
            .CreateLogger("SmartSociety.Api.RateLimiting");
        logger.LogWarning(new EventId(1004, "RateLimitExceeded"),
            "Request rejected with status {StatusCode}; trace {TraceId}.",
            StatusCodes.Status429TooManyRequests, context.HttpContext.TraceIdentifier);
        return ValueTask.CompletedTask;
    };
    options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 20,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
});
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.MapInboundClaims = false;
    options.IncludeErrorDetails = false;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = issuer,
        ValidateAudience = true,
        ValidAudience = audience,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
        ClockSkew = TimeSpan.FromSeconds(30)
    };
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            var sessionId = context.Principal?.FindFirstValue("sid");
            var userId = context.Principal?.FindFirstValue("sub");
            if (!Guid.TryParse(sessionId, out var id) || string.IsNullOrEmpty(userId))
            {
                context.Fail("Invalid session.");
                return;
            }

            var db = context.HttpContext.RequestServices.GetRequiredService<SocietyDbContext>();
            var active = await db.RefreshSessions.AnyAsync(
                session => session.Id == id && session.UserId == userId &&
                    session.RevokedAt == null && session.ExpiresAt > DateTimeOffset.UtcNow,
                context.HttpContext.RequestAborted);
            if (!active)
            {
                context.Fail("Session expired or revoked.");
                return;
            }

            var users = context.HttpContext.RequestServices.GetRequiredService<UserManager<IdentityUser>>();
            var signIn = context.HttpContext.RequestServices.GetRequiredService<SignInManager<IdentityUser>>();
            var user = await users.FindByIdAsync(userId);
            if (user is null || await users.IsLockedOutAsync(user) || !await signIn.CanSignInAsync(user))
            {
                context.Fail("Account cannot sign in.");
            }
        },
        OnChallenge = async context =>
            await AccessAudit.RecordAsync(context.HttpContext, null, "Access", "ProtectedEndpoint",
                AuditOutcome.Denied),
        OnForbidden = async context =>
            await AccessAudit.RecordAsync(context.HttpContext,
                context.HttpContext.User.FindFirstValue("sub"), "Access", "ProtectedEndpoint",
                AuditOutcome.Denied)
    };
});
builder.Services.AddAuthorization();
if (enableSwagger)
{
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(options =>
    {
        options.SwaggerDoc("v1", new OpenApiInfo { Title = "Smart Society API", Version = "v1" });
        options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Enter the access token obtained from login."
        });
        options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = []
        });
        options.OperationFilter<SwaggerOperationFilter>();
    });
}
builder.Services.AddSingleton(new TokenSettings(issuer, audience, signingKey));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<InfrastructureClock>();
builder.Services.AddSingleton<IClock>(
    services => services.GetRequiredService<InfrastructureClock>());
builder.Services.AddSingleton<SocietyWorkflows>();
builder.Services.AddSingleton<ResidentWorkflows>();
builder.Services.AddSingleton<DocumentWorkflows>();
builder.Services.AddSingleton<BillingWorkflows>();
builder.Services.AddSingleton<PaymentWorkflows>();
builder.Services.AddSingleton<ReportWorkflows>();
builder.Services.AddSingleton<NotificationWorkflows>();
builder.Services.AddScoped<SocietyAccessReader>();
builder.Services.AddScoped<ISocietyAccessReader>(services => services.GetRequiredService<SocietyAccessReader>());
builder.Services.AddScoped<ISocietyPermissionReader>(services => services.GetRequiredService<SocietyAccessReader>());
builder.Services.AddScoped<SocietyAuthorization>();
builder.Services.AddScoped<ISocietyResourcePolicy, SocietyProfilePolicy>();
builder.Services.AddScoped<ISocietyResourcePolicy, SocietyManagementPolicy>();
builder.Services.AddScoped<ISocietyResourcePolicy, ResidentResourcePolicy>();
builder.Services.AddScoped<ISocietyResourcePolicy, BillingResourcePolicy>();
builder.Services.AddScoped<SmartSociety.Application.Auditing.IAuditWriter, AuditWriter>();
builder.Services.AddScoped<IFinancialTransactionStore, EfFinancialTransactionStore>();
builder.Services.AddScoped<IUnitOfWork>(
    services => services.GetRequiredService<IFinancialTransactionStore>());
builder.Services.AddScoped<FinancialTransactionWorkflow>();
builder.Services.AddScoped<FinancialTransaction>();
builder.Services.AddScoped<IFinancialTransaction>(
    services => services.GetRequiredService<FinancialTransaction>());
builder.Services.AddScoped<IPenaltyCalculator, PenaltyCalculator>();
builder.Services.AddScoped<IInvoicePaymentRequestService, InvoicePaymentRequestService>();
builder.Services.AddScoped<ISocietyService, SocietyService>();
builder.Services.AddScoped<IResidentService, ResidentService>();
builder.Services.AddScoped<IDocumentStore, DocumentStore>();
builder.Services.AddScoped<IInvoiceService, InvoiceService>();
builder.Services.AddScoped<IInvoiceNotifications, InvoiceNotifications>();
builder.Services.AddScoped<PaymentService>();
builder.Services.AddScoped<IPaymentService>(services => services.GetRequiredService<PaymentService>());
builder.Services.AddScoped<IAdvanceAllocator>(services => services.GetRequiredService<PaymentService>());
builder.Services.AddScoped<IPaymentNotifications, PaymentNotifications>();
builder.Services.AddScoped<IEmailNotificationSender, EmailSender>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IReportService, ReportService>();

var app = builder.Build();

if (provisionFirstAdmin)
{
    await InitialPlatformAdminProvisioner.RunAsync(app.Services);
    return;
}

app.UseMiddleware<ApiErrors>();
app.Use(async (context, next) =>
{
    if (!context.Request.IsHttps)
    {
        await Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "HTTPS is required.")
            .ExecuteAsync(context);
        return;
    }

    await next(context);
});
app.UseCors();
app.UseRateLimiter();
app.Use((context, next) =>
{
    AccessAudit.MarkRateLimitPassed(context);
    return next(context);
});
app.UseWhen(context => !context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase),
    branch =>
    {
        branch.UseDefaultFiles();
        branch.UseStaticFiles();
    });
if (enableSwagger)
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.UseAuthentication();
app.UseAuthorization();
if (enableEndpoints || enableUnverifiedEndpoints)
{
    app.MapAuthEndpoints();
    app.MapSocietyProfileEndpoints();
    app.MapSocietyEndpoints();
    app.MapResidentEndpoints();
    app.MapInvoiceEndpoints();
    app.MapPaymentEndpoints();
    app.MapReportEndpoints();
    app.MapGet("/api/v1/me/societies", async (
        HttpContext context, ISocietyAccessReader access, int? page, int? pageSize, CancellationToken cancellationToken) =>
    {
        var userId = context.User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId))
        {
            await AccessAudit.RecordAsync(context, null, "List", "SocietyMembership", AuditOutcome.Denied);
            return Results.Unauthorized();
        }

        var currentPage = page ?? 1;
        var currentPageSize = pageSize ?? 20;
        if (currentPage < 1 || currentPageSize is < 1 or > 100 ||
            ((long)currentPage - 1) * currentPageSize > int.MaxValue)
        {
            await AccessAudit.RecordAsync(context, userId, "List", "SocietyMembership", AuditOutcome.Denied);
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid pagination.");
        }

        var result = await access.GetSocietiesAsync(userId, currentPage, currentPageSize, cancellationToken);
        await AccessAudit.RecordAsync(context, userId, "List", "SocietyMembership", AuditOutcome.Allowed);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(result);
    }).RequireAuthorization().WithMetadata(new AccessAuditMetadata("List", "SocietyMembership"));
}
else
{
    app.Logger.LogWarning(new EventId(1003, "AuthenticationEndpointsDisabled"),
        "Authentication endpoints are disabled pending database verification.");
}

app.MapFallback((HttpContext context) =>
{
    if ((!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method)) ||
        context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase) ||
        context.Request.GetTypedHeaders().Accept?.Any(value =>
            string.Equals(value.MediaType.Value, "text/html", StringComparison.OrdinalIgnoreCase)) != true ||
        string.IsNullOrEmpty(app.Environment.WebRootPath))
    {
        return Results.NotFound();
    }

    var indexPath = Path.Combine(app.Environment.WebRootPath, "index.html");
    return File.Exists(indexPath) ? Results.File(indexPath, "text/html") : Results.NotFound();
});

app.Run();
