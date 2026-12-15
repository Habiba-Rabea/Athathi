using Athathi;
using Athathi.Authorization;
using Athathi.Data;
using Athathi.Filters;
using Athathi.Hubs;
using Athathi.Integrations.AI;
using Athathi.Integrations.Email;
using Athathi.Integrations.Payments;
using Athathi.Integrations.Shipping;
using Athathi.Middleware;
using Athathi.Models.Entities.Identity;
using Athathi.Services.Background;
using Athathi.Services.Implementations;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Languages: English (default) and Arabic. Arabic texts live in Resources/SharedResource.ar.resx.
builder.Services.AddLocalization(o => o.ResourcesPath = "Resources");
builder.Services.AddControllersWithViews()
    .AddViewLocalization()
    .AddDataAnnotationsLocalization(o =>
        o.DataAnnotationLocalizerProvider = (type, factory) => factory.Create(typeof(SharedResource)));

// Database
builder.Services.AddDbContext<ApplicationDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Identity: users keyed by Guid, roles stored in the same database
builder.Services.AddIdentity<ApplicationUser, IdentityRole<Guid>>(o =>
{
    o.User.RequireUniqueEmail = true;
    o.Password.RequiredLength = 8;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/Account/Login";            // where anonymous users are sent
    o.AccessDeniedPath = "/Account/AccessDenied";
});

// Forwarded headers for reverse proxy / HTTPS termination on hosting
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownNetworks.Clear();
    o.KnownProxies.Clear();
});

// Our services (Interface -> Implementation)
builder.Services.AddScoped<IAccountService, AccountService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<IVendorService, VendorService>();
builder.Services.AddScoped<IAddressService, AddressService>();
builder.Services.AddScoped<IShippingCalculationService, ShippingCalculationService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<ICheckoutService, CheckoutService>();
builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.AddScoped<IRefundService, RefundService>();
builder.Services.AddScoped<IReturnService, ReturnService>();
builder.Services.AddScoped<IStockService, StockService>();
builder.Services.AddScoped<IQuoteService, QuoteService>();
builder.Services.AddScoped<IDesignService, DesignService>();
builder.Services.AddScoped<ICustomRequestService, CustomRequestService>();
builder.Services.AddScoped<IFileStorageService, FileStorageService>();
builder.Services.AddScoped<IChatService, ChatService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<IReviewService, ReviewService>();
builder.Services.AddScoped<IComplaintService, ComplaintService>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddScoped<IPayoutService, PayoutService>();
builder.Services.AddScoped<IAuditLogService, AuditLogService>();

// Integrations: each one sits behind an interface so the real provider can be swapped or faked in tests
builder.Services.AddHttpClient("ai", client => client.Timeout = TimeSpan.FromSeconds(120));
builder.Services.AddHttpClient("download", client => client.Timeout = TimeSpan.FromSeconds(60));
builder.Services.AddScoped<IAIProvider, AIProvider>();
builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
builder.Services.AddScoped<DesignAIService>();

// Paymob (card payments only). Secrets come from user-secrets / environment variables, never from the repo.
builder.Services.AddOptions<PaymobCardOptions>()
    .Bind(builder.Configuration.GetSection(PaymobCardOptions.SectionName))
    .Validate(o => builder.Environment.IsDevelopment() || o.IsConfigured,
        "Paymob is not configured. Set Payments:Paymob:ApiKey, CardIntegrationId, IframeId and HmacSecret.")
    .ValidateOnStart();
builder.Services.AddHttpClient(PaymobCardService.HttpClientName, (sp, client) =>
{
    var options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<PaymobCardOptions>>().Value;
    client.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(Math.Max(5, options.RequestTimeoutSeconds));
});
builder.Services.AddSingleton<IPaymobCardService, PaymobCardService>();
builder.Services.AddHttpClient<IShippingProviderClient, ShippingProviderClient>(client => client.Timeout = TimeSpan.FromSeconds(30));
builder.Services.AddHostedService<PayoutBackgroundService>();
builder.Services.AddHostedService<PaymentMaintenanceBackgroundService>();

// Filters and authorization policies
builder.Services.AddScoped<VendorVerificationFilter>();
builder.Services.AddAppAuthorization();
// Chat: real-time messages through SignalR
builder.Services.AddSignalR();
// "Continue with Google / Facebook". A provider is switched on only when its keys exist in the settings
// (use User Secrets, never commit them): Authentication:Google:ClientId / ClientSecret and Authentication:Facebook:AppId / AppSecret.
var externalLogins = builder.Services.AddAuthentication();
var googleId = builder.Configuration["Authentication:Google:ClientId"];
var googleSecret = builder.Configuration["Authentication:Google:ClientSecret"];
if (!string.IsNullOrWhiteSpace(googleId) && !string.IsNullOrWhiteSpace(googleSecret))
    externalLogins.AddGoogle(o => { o.ClientId = googleId; o.ClientSecret = googleSecret; });

var facebookId = builder.Configuration["Authentication:Facebook:AppId"];
var facebookSecret = builder.Configuration["Authentication:Facebook:AppSecret"];
if (!string.IsNullOrWhiteSpace(facebookId) && !string.IsNullOrWhiteSpace(facebookSecret))
    externalLogins.AddFacebook(o => { o.AppId = facebookId; o.AppSecret = facebookSecret; });

var app = builder.Build();

app.UseForwardedHeaders();
app.UseMiddleware<ExceptionHandlingMiddleware>();   // logs unhandled errors, then shows the friendly error page
if (!app.Environment.IsDevelopment()) app.UseHsts();

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseMiddleware<RequestLoggingMiddleware>();   // one log line per request

// Picks the language for each request: cookie (set by the language button), then the browser's language, else English.
var supportedCultures = new[] { "en", "ar" };
app.UseRequestLocalization(new RequestLocalizationOptions()
    .SetDefaultCulture("en")
    .AddSupportedCultures(supportedCultures)
    .AddSupportedUICultures(supportedCultures));
app.UseRouting();
app.UseAuthentication();   // who are you?
app.UseAuthorization();    // are you allowed?

// Apply pending EF Core migrations, then seed roles and optional Admin user
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await db.Database.MigrateAsync();

    await DbInitializer.InitializeAsync(scope.ServiceProvider);
    await DbInitializer.SeedAdminAsync(scope.ServiceProvider);
}

app.MapControllerRoute("areas", "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
app.MapHub<ChatHub>("/hubs/chat");

app.Run();
