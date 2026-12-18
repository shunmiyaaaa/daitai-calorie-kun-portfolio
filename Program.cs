using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Calory.Data;
using Calory.Services;
using Npgsql;
using System.Security.Claims;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

Uri? publicOrigin = null;
var publicOriginValue = builder.Configuration["Application:PublicOrigin"];
if (!string.IsNullOrWhiteSpace(publicOriginValue))
    publicOrigin = PublicOrigin.Parse(publicOriginValue);

if (!builder.Environment.IsDevelopment() && (string.IsNullOrWhiteSpace(builder.Configuration["AllowedHosts"]) || builder.Configuration["AllowedHosts"] == "*"))
    throw new InvalidOperationException("本番環境では AllowedHosts に公開ホスト名を設定してください。");

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
if (!builder.Environment.IsDevelopment())
{
    var rdsRootCertificate = builder.Configuration["Database:RdsRootCertificate"]
        ?? "/etc/pki/ca-trust/source/anchors/aws-rds-global-bundle.pem";
    if (!File.Exists(rdsRootCertificate))
        throw new InvalidOperationException($"RDS CA証明書が見つかりません: {rdsRootCertificate}");
    var secureConnection = new NpgsqlConnectionStringBuilder(connectionString)
    {
        SslMode = SslMode.VerifyFull,
        RootCertificate = rdsRootCertificate
    };
    connectionString = secureConnection.ConnectionString;
}
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(connectionString, npgsql =>
        npgsql.EnableRetryOnFailure(5, TimeSpan.FromSeconds(5), null)));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

builder.Services.AddDataProtection().SetApplicationName("Calory").PersistKeysToDbContext<ApplicationDbContext>();
builder.Services.AddDefaultIdentity<IdentityUser>(options =>
    {
        options.SignIn.RequireConfirmedAccount = true;
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.User.RequireUniqueEmail = true;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>();
var googleClientId = builder.Configuration["Authentication:Google:ClientId"];
var googleClientSecret = builder.Configuration["Authentication:Google:ClientSecret"];
if (string.IsNullOrWhiteSpace(googleClientId) != string.IsNullOrWhiteSpace(googleClientSecret))
    throw new InvalidOperationException("Googleログインを使用する場合はClientIdとClientSecretの両方を設定してください。");
if (!string.IsNullOrWhiteSpace(googleClientId) && !string.IsNullOrWhiteSpace(googleClientSecret))
{
    builder.Services.AddAuthentication().AddGoogle(options =>
    {
        options.ClientId = googleClientId;
        options.ClientSecret = googleClientSecret;
        options.ClaimActions.MapJsonKey(GoogleIdentityClaims.EmailVerifiedClaimType, "verified_email", ClaimValueTypes.Boolean);
        options.ClaimActions.MapJsonKey(GoogleIdentityClaims.OidcEmailVerifiedClaimType, "email_verified", ClaimValueTypes.Boolean);
        options.Events.OnRemoteFailure = context =>
        {
            context.HandleResponse();
            context.Response.Redirect("/Identity/Account/Login?externalError=1");
            return Task.CompletedTask;
        };
    });
}
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.FromMinutes(1);
    options.OnRefreshingPrincipal = MfaClaimRefresh.PreserveAsync;
});
builder.Services.AddScoped<IAuthorizationHandler, MasterTwoFactorHandler>();
builder.Services.AddAuthorization(options => options.AddPolicy("MasterOnly", policy =>
{
    policy.RequireRole(MasterRole.Name);
    policy.AddRequirements(new MasterTwoFactorRequirement());
}));
builder.Services.AddRazorPages(options =>
    options.Conventions.AuthorizeFolder("/Admin", "MasterOnly"));
builder.Services.AddScoped<IBmrCalculator, BmrCalculator>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IBusinessClock, BusinessClock>();
builder.Services.AddScoped<IAiDailyUsageService, AiDailyUsageService>();
builder.Services.AddScoped<IUserRegistrationService, UserRegistrationService>();
builder.Services.AddScoped<IAdminAuditService, AdminAuditService>();
builder.Services.AddScoped<IAppEmailSender, SmtpEmailSender>();
builder.Services.Configure<OpenAiOptions>(builder.Configuration.GetSection("OpenAI"));
builder.Services.AddHttpClient<ICalorieEstimationService, CalorieEstimationService>(c => { c.BaseAddress = new Uri("https://api.openai.com/v1/"); c.Timeout = TimeSpan.FromSeconds(60); });
builder.Services.Configure<FormOptions>(o => { o.ValueLengthLimit = 4096; o.MultipartBodyLengthLimit = 64 * 1024; });
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 64 * 1024);
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.ForwardLimit = 1;
});
builder.Services.ConfigureApplicationCookie(o =>
{
    o.Cookie.HttpOnly = true;
    o.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    o.Cookie.SameSite = SameSiteMode.Lax;
    // IsPersistent=true（「ログイン状態を保持する」）の場合の保持期間。
    // 未選択の場合はセッションCookieのため、ブラウザ終了時に破棄される。
    o.ExpireTimeSpan = TimeSpan.FromDays(30);
    o.SlidingExpiration = true;
});
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("ai", context => RateLimitPartition.GetConcurrencyLimiter(context.User.Identity?.Name ?? context.Connection.RemoteIpAddress?.ToString() ?? "anonymous", _ => new ConcurrencyLimiterOptions { PermitLimit = 1, QueueLimit = 0 }));
    o.AddPolicy("login", context => context.Request.Method != HttpMethods.Post
        ? RateLimitPartition.GetNoLimiter("login-read")
        : RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    o.AddPolicy("registration", context => context.Request.Method != HttpMethods.Post
        ? RateLimitPartition.GetNoLimiter("registration-read")
        : RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions { PermitLimit = 3, Window = TimeSpan.FromHours(1), QueueLimit = 0 }));
    o.AddPolicy("password-reset", context => context.Request.Method != HttpMethods.Post
        ? RateLimitPartition.GetNoLimiter("password-reset-read")
        : RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(15), QueueLimit = 0 }));
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    app.Logger.LogInformation("Applying database migrations.");
    await db.Database.MigrateAsync();
    app.Logger.LogInformation("Database migrations applied.");
    await InitialAdminSeeder.SeedAsync(scope.ServiceProvider, builder.Configuration, app.Logger);
}

app.UseForwardedHeaders();

if (publicOrigin is not null)
{
    app.Use(async (context, next) =>
    {
        PublicOrigin.Apply(context.Request, publicOrigin);
        await next();
    });
}

if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.Use(async (context, next) =>
{
    context.Response.OnStarting(() =>
    {
        var headers = context.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers.Append("Referrer-Policy", "strict-origin-when-cross-origin");
        headers.ContentSecurityPolicy = "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; font-src 'self'; object-src 'none'; base-uri 'self'; frame-ancestors 'none'; form-action 'self' https://accounts.google.com";
        headers.Append("Permissions-Policy", "camera=(), microphone=(), geolocation=()");
        return Task.CompletedTask;
    });
    await next();
});

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();
app.UseAuthentication();
app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true || context.Request.Path.StartsWithSegments("/Identity/Account"))
    {
        context.Response.Headers.CacheControl = "no-store, private";
        context.Response.Headers.Pragma = "no-cache";
    }
    await next();
});
app.UseAuthorization();
app.UseRateLimiter();

app.MapRazorPages();

app.Run();
