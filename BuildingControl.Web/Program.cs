using BuildingControl.Web.Data;
using BuildingControl.Web.Models;
using BuildingControl.Web.Notifications;
using BuildingControl.Web.Security;
using BuildingControl.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

builder.Services.AddDefaultIdentity<IdentityUser>(options =>
{
    options.SignIn.RequireConfirmedAccount = false;
    // Вимоги до пароля
    options.Password.RequiredLength = 8;
    options.Password.RequireDigit = true;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;
    // Блокування: 3 невдалі спроби → 5 хвилин
    options.Lockout.MaxFailedAccessAttempts = 3;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    options.Lockout.AllowedForNewUsers = true;
})
.AddRoles<IdentityRole>()
.AddErrorDescriber<UkrainianIdentityErrorDescriber>()
.AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "BuildingControl.Auth";
    options.Cookie.HttpOnly = true;                 // JavaScript не може прочитати cookie
    options.ExpireTimeSpan = TimeSpan.FromMinutes(20);
    options.SlidingExpiration = true;               // активність користувача продовжує сеанс
    options.LoginPath = "/Identity/Account/Login";
    options.AccessDeniedPath = "/Identity/Account/AccessDenied";
});

builder.Services.AddControllersWithViews();
builder.Services.Configure<Microsoft.AspNetCore.Mvc.RazorPages.RazorPagesOptions>(options =>
{
    options.Conventions.AllowAnonymousToAreaPage("Identity", "/Account/Login");
    options.Conventions.AllowAnonymousToAreaPage("Identity", "/Account/Register");
});
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();

    options.AddPolicy("CanSaveReadings", policy =>
    {
        policy.RequireRole(AppRoles.Operator, AppRoles.Technician, AppRoles.Admin);
    });

    // Керування механізмами: оператор, технічний спеціаліст, адміністратор
    options.AddPolicy("CanControl", policy =>
    {
        policy.RequireRole(AppRoles.Operator, AppRoles.Technician, AppRoles.Admin);
    });

    options.AddPolicy("CanConfigure", policy =>
    {
        policy.RequireRole(AppRoles.Technician, AppRoles.Admin);
    });
});
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.FromMinutes(1);
});
builder.Services.Configure<MqttSettings>(builder.Configuration.GetSection("Mqtt"));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<LiveValuesCache>();
builder.Services.AddSingleton<ActuatorStateCache>();
builder.Services.AddSingleton<SimulatorStatusCache>();
builder.Services.AddSingleton<SchemeConfigService>();
builder.Services.Configure<TelegramOptions>(
    builder.Configuration.GetSection("Telegram"));
builder.Services.AddHttpClient();
builder.Services.AddSingleton<INotificationChannel, TelegramChannel>();
builder.Services.AddSingleton<INotificationChannel, LogChannel>();
builder.Services.AddSingleton<NotificationService>();
builder.Services.AddSingleton<AlarmMonitor>();
builder.Services.AddSingleton<ICommandPublisher, MqttCommandPublisher>();
builder.Services.AddScoped<CommandService>();
builder.Services.AddSingleton<HistoryRecorder>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<HistoryRecorder>());
builder.Services.AddSingleton<MqttListener>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<MqttListener>());

var app = builder.Build();

using (IServiceScope scope = app.Services.CreateScope())
{
    // Міграції Code First застосовуються під час запуску
    ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await db.Database.MigrateAsync();
    await IdentitySeeder.SeedAsync(scope.ServiceProvider);

    // Межі аварій, збережені технічним спеціалістом
    SchemeConfigService scheme = scope.ServiceProvider.GetRequiredService<SchemeConfigService>();
    foreach (AlarmLimit limit in await db.AlarmLimits.ToListAsync())
    {
        scheme.UpdateLimits(limit.Topic, limit.Min, limit.Max, limit.UpdatedBy, limit.UpdatedAtUtc);
    }
}

if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Scheme}/{action=Index}/{id?}");
app.MapRazorPages();

app.Run();
