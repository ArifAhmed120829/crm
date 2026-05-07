using CRM.DataAccess.Data;
using CRM.DataAccess.Repositories;
using CRM.DataAccess.Repositories.Implementations;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.IdentityModel.Tokens;
using OfficeOpenXml;

ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

var builder = WebApplication.CreateBuilder(args);

// ---------------- SERVICES ----------------

// HttpContextAccessor - needed for IP/UserAgent in service-layer audit logs
builder.Services.AddHttpContextAccessor();

// MVC
builder.Services.AddControllersWithViews()
    .AddJsonOptions(options =>
    {
        // Add JsonStringEnumConverter to support enum string serialization as backup
        options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    });

// Swagger/OpenAPI
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "CRM Mobile API",
        Version = "v1",
        Description = "CRM API for mobile application authentication and operations"
    });

    // Include XML comments
    var xmlFile = $"{System.Reflection.Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = System.IO.Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (System.IO.File.Exists(xmlPath))
    {
        options.IncludeXmlComments(xmlPath);
    }

    // Bearer token authentication
    options.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme. Enter 'Bearer' [space] and then your token in the text input below.",
        Name = "Authorization",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });

    options.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });

    // Filter to only show mobile API controllers (route starts with api/mobile or api/auth)
    options.DocInclusionPredicate((docName, apiDesc) =>
    {
        var controllerActionDescriptor = apiDesc.ActionDescriptor as Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor;
        if (controllerActionDescriptor == null) return false;

        var routeTemplate = controllerActionDescriptor.AttributeRouteInfo?.Template ?? "";
        return routeTemplate.StartsWith("api/mobile", StringComparison.OrdinalIgnoreCase)
            || routeTemplate.StartsWith("api/auth", StringComparison.OrdinalIgnoreCase);
    });

    // Resolve duplicate schema names by using full type name
    options.CustomSchemaIds(type => type.FullName?.Replace("+", ".") ?? type.Name);
});

// Configure Kestrel limits
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 100 * 1024 * 1024; // 100MB
});

// Configure Form limits
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 100 * 1024 * 1024; // 100MB
});

// SignalR
builder.Services.AddSignalR();

// Memory Cache
builder.Services.AddMemoryCache();

// Authentication
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Auth/Login";
        options.LogoutPath = "/Auth/Logout";
        options.AccessDeniedPath = "/Auth/AccessDenied";

        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;

        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.Cookie.SameSite = SameSiteMode.Lax;

        // Important when app runs under /crm
        options.Cookie.Path = "/crm";
    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new Microsoft.IdentityModel.Tokens.TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(
                System.Text.Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"] ?? throw new InvalidOperationException("JWT Key not configured")))
        };
    });

// Forwarded headers for reverse proxy
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor |
        ForwardedHeaders.XForwardedProto|ForwardedHeaders.XForwardedHost;

        // Allow nginx proxy
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

// DbContext
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

builder.Services.AddDbContext<AppDbContext>(options =>
{
    options.UseNpgsql(connectionString);
});

AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

// ---------------- REPOSITORIES ----------------

builder.Services.AddScoped<ILeadRepository, LeadRepository>();
builder.Services.AddScoped<ICampaignRepository, CampaignRepository>();
builder.Services.AddScoped<IProductRepository, ProductRepository>();
builder.Services.AddScoped<IPreScanLeadRepository, PreScanLeadRepository>();
builder.Services.AddScoped<IClientCompanyRepository, ClientCompanyRepository>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<ICommunicationRepository, CommunicationRepository>();
builder.Services.AddScoped<IDealRepository, DealRepository>();
builder.Services.AddScoped<IAccountRepository, AccountRepository>();
builder.Services.AddScoped<CRM.DataAccess.Repositories.Interfaces.IUserCompanyRepository, CRM.DataAccess.Repositories.Implementations.UserCompanyRepository>();
builder.Services.AddScoped<CRM.DataAccess.Repositories.Interfaces.IUserActivityLogRepository, CRM.DataAccess.Repositories.Implementations.UserActivityLogRepository>();

// ---------------- SERVICES ----------------

builder.Services.AddScoped<CRM.Application.Services.ContactCopyService>();
builder.Services.AddScoped<CRM.Application.Services.IEmailService, CRM.Application.Services.EmailService>();
builder.Services.AddScoped<CRM.Application.Services.ActivityTemplateService>();
builder.Services.AddScoped<CRM.Application.Services.IActivityHistoryService, CRM.Application.Services.ActivityHistoryService>();

// MailCraft Email Integration Services
// Register HttpClient first, then the service
builder.Services.AddHttpClient<CRM.Application.Services.IMailCraftService, CRM.Application.Services.MailCraftService>();

// File Management Services
builder.Services.AddScoped<CRM.Application.Services.FileManagement.Interfaces.IEncryptionService, CRM.Application.Services.FileManagement.EncryptionService>();
builder.Services.AddScoped<CRM.Application.Services.FileManagement.Interfaces.IStorageService, CRM.Application.Services.FileManagement.StorageService>();
builder.Services.AddScoped<CRM.Application.Services.FileManagement.Interfaces.ITokenService, CRM.Application.Services.FileManagement.TokenService>();
builder.Services.AddSingleton<CRM.Application.Services.FileManagement.Interfaces.ICacheService, CRM.Application.Services.FileManagement.CacheService>();
builder.Services.AddScoped<CRM.Application.Services.FileManagement.Interfaces.IAuditService, CRM.Application.Services.FileManagement.AuditService>();
builder.Services.AddScoped<CRM.Application.Services.FileManagement.Interfaces.IPermissionService, CRM.Application.Services.FileManagement.PermissionService>();
builder.Services.AddScoped<CRM.Application.Services.FileManagement.Interfaces.IFolderService, CRM.Application.Services.FileManagement.FolderService>();
builder.Services.AddScoped<CRM.Application.Services.FileManagement.Interfaces.IFileManagerService, CRM.Application.Services.FileManagement.FileManagerService>();
builder.Services.AddScoped<CRM.Application.Services.FileManagement.Interfaces.IShareService, CRM.Application.Services.FileManagement.ShareService>();
builder.Services.AddScoped<CRM.Application.Services.FileManagement.Interfaces.INotificationService, CRM.Application.Services.FileManagement.NotificationService>();
builder.Services.AddScoped<CRM.Application.Services.FileManagement.Interfaces.IAVScannerService, CRM.Application.Services.FileManagement.AVScannerService>();
builder.Services.AddScoped<CRM.Application.Services.FileManagement.SecurityEventLogger>();

// Exception Handler
builder.Services.AddExceptionHandler<CRM.Application.Middleware.GlobalExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddHostedService<CRM.Application.Services.NegotiationExpiryService>();
builder.Services.AddHostedService<CRM.Application.Services.StageDurationNotificationService>();
builder.Services.AddHostedService<CRM.Application.Services.ReminderEmailService>();
builder.Services.AddHostedService<CRM.Application.Services.ReplyFetchService>();

// Redis Configuration
// Use abortConnect=false so the app starts even if Redis is temporarily unavailable.
// The retry worker will recover any Pending logs once Redis comes back.
var redisConnectionString = builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379";
var redisConfigOptions = StackExchange.Redis.ConfigurationOptions.Parse(redisConnectionString);
redisConfigOptions.AbortOnConnectFail = false; // Don't crash startup if Redis is down
builder.Services.AddSingleton<StackExchange.Redis.IConnectionMultiplexer>(
    StackExchange.Redis.ConnectionMultiplexer.Connect(redisConfigOptions));

// CRM Notification System
var enableRedisNotifications = builder.Configuration.GetValue<bool>("EnableRedisNotifications");

// CrmNotificationService is always registered as a concrete scoped service so that
// NotificationProcessor can inject it directly (avoids circular DI when Redis is enabled).
builder.Services.AddScoped<CRM.Application.Services.CrmNotificationService>();
builder.Services.AddScoped<CRM.Application.Services.INotificationProcessor, CRM.Application.Services.NotificationProcessor>();

if (enableRedisNotifications)
{
    // Redis pipeline: publisher abstraction + Redis-backed ICrmNotificationService
    builder.Services.AddScoped<CRM.Application.Services.INotificationPublisher, CRM.Application.Services.RedisNotificationPublisher>();
    builder.Services.AddScoped<CRM.Application.Services.ICrmNotificationService, CRM.Application.Services.RedisCrmNotificationService>();
    builder.Services.AddHostedService<CRM.Application.Services.RedisNotificationSubscriberService>();
    builder.Services.AddHostedService<CRM.Application.Services.NotificationRetryWorker>();
}
else
{
    // Feature toggle off: route directly to the original synchronous service — zero Redis dependency.
    builder.Services.AddScoped<CRM.Application.Services.ICrmNotificationService>(
        sp => sp.GetRequiredService<CRM.Application.Services.CrmNotificationService>());
}

builder.Services.AddHostedService<CRM.Application.Services.NotificationBackgroundService>();

// Lead Scoring Services
builder.Services.AddScoped<CRM.Application.Services.ILeadScoringService, CRM.Application.Services.LeadScoringService>();
builder.Services.AddScoped<CRM.Application.Services.IFirmographicScoringService, CRM.Application.Services.FirmographicScoringService>();
builder.Services.AddScoped<CRM.Application.Services.IBehavioralScoringService, CRM.Application.Services.BehavioralScoringService>();
builder.Services.AddScoped<CRM.Application.Services.LeadScoringConfigurationService>();
builder.Services.AddScoped<CRM.Application.Services.PersonaScoringService>();
builder.Services.AddScoped<CRM.Application.Services.LeadScoringSimpleService>();

// Validate MailCraft configuration
var mailCraftConfig = builder.Configuration.GetSection("MailCraft");
if (string.IsNullOrEmpty(mailCraftConfig["BaseUrl"]) || 
    string.IsNullOrEmpty(mailCraftConfig["ApiKey"]))
{
    var logger = LoggerFactory.Create(config => config.AddConsole()).CreateLogger("Startup");
    logger.LogWarning("MailCraft configuration is incomplete. Email sending will use SMTP only. " +
        "To enable MailCraft integration, configure MailCraft:BaseUrl and MailCraft:ApiKey in appsettings.json");
}

var app = builder.Build();

// Reverse proxy headers
app.UseForwardedHeaders();

// IMPORTANT: base path for nginx location /crm
// Comment this out when running locally on localhost
app.UsePathBase("/crm");
// ---------------- PIPELINE ----------------

// Exception Handler
app.UseExceptionHandler();

// Swagger
if (app.Environment.IsDevelopment() || app.Environment.IsProduction())
{
    app.UseSwagger(options =>
    {
        options.PreSerializeFilters.Add((swagger, httpReq) =>
        {
            swagger.Servers = new List<Microsoft.OpenApi.Models.OpenApiServer>
            {
                new Microsoft.OpenApi.Models.OpenApiServer { Url = $"{httpReq.Scheme}://{httpReq.Host.Value}/crm" }
            };
        });
    });
    
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/crm/swagger/v1/swagger.json", "CRM Mobile API v1");
        options.RoutePrefix = "swagger";
    });
}

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}



app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.Use(async (context, next) =>
{
    Console.WriteLine($"PathBase: {context.Request.PathBase}");
    Console.WriteLine($"Request Path: {context.Request.Path}");
    await next();
});

// Redirect unauthenticated users
app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value?.ToLower() ?? "";

    var publicPaths = new[]
    {
        "/auth/login",
        "/auth/register",
        "/auth/index",
        "/auth/sendverificationcode",
        "/auth/verifyotp",
        "/auth/validatepassword",
        "/auth/getcompanyinfo",
        "/auth/completeregistration",
        "/auth/sendpasswordresetcode",
        "/auth/verifypasswordresetcode",
        "/auth/resetpassword",
        "/api/auth/login",
        "/api/auth/send-verification-code",
        "/api/auth/verify-otp",
        "/api/auth/validate-password",
        "/api/auth/get-company-info",
        "/api/auth/complete-registration",
        "/api/auth/send-password-reset-code",
        "/api/auth/verify-password-reset-code",
        "/api/auth/reset-password",
        "/api/public/shares",
        "/share/",
        "/swagger",
        "/api/mobile"
    };

    if (!context.User.Identity?.IsAuthenticated ?? true)
    {
        // Mobile API routes: let JWT [Authorize] handle it, don't block here
        if (path.StartsWith("/api/mobile/"))
        {
            await next();
            return;
        }

        if (!publicPaths.Any(p => path.StartsWith(p)) &&
            !path.Contains("/css/") &&
            !path.Contains("/js/") &&
            !path.Contains("/lib/"))
        {
            // For non-mobile API requests, return 401 instead of redirecting
            if (path.StartsWith("/api/"))
            {
                context.Response.StatusCode = 401;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsync("{\"success\":false,\"message\":\"Unauthorized\"}");
                return;
            }

            context.Response.Redirect("/crm/Auth/Login");
            return;
        }
    }

    await next();
});

// Static files
app.MapStaticAssets();

// SignalR Hub
app.MapHub<CRM.Application.Services.FileManagement.FileNotificationHub>("/fileNotificationHub");

// API Controllers (Mobile API etc.)
app.MapControllers();

// Routes
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();

public partial class Program { }
