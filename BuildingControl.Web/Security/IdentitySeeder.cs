using Microsoft.AspNetCore.Identity;

namespace BuildingControl.Web.Security;

// Створює ролі, обліковий запис адміністратора і (за наявності в конфігурації) демонстраційних користувачів.
// Паролі задаються в appsettings.Development.json або User Secrets і не потрапляють у репозиторій.
public class IdentitySeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        RoleManager<IdentityRole> roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        UserManager<IdentityUser> userManager = services.GetRequiredService<UserManager<IdentityUser>>();
        IConfiguration config = services.GetRequiredService<IConfiguration>();

        foreach (string role in AppRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        string? email = config["AdminAccount:Email"];
        string? password = config["AdminAccount:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "Задайте AdminAccount:Email і AdminAccount:Password в appsettings.Development.json або User Secrets");
        }
        await EnsureUserAsync(userManager, email, password, AppRoles.Admin);

        foreach (IConfigurationSection demo in config.GetSection("DemoUsers").GetChildren())
        {
            string? demoEmail = demo["Email"];
            string? demoPassword = demo["Password"];
            string? demoRole = demo["Role"];
            if (!string.IsNullOrWhiteSpace(demoEmail) && !string.IsNullOrWhiteSpace(demoPassword)
                && demoRole != null)
            {
                // Role = "none" — користувач без ролі (лише перегляд мнемосхеми)
                await EnsureUserAsync(userManager, demoEmail, demoPassword,
                    AppRoles.All.Contains(demoRole) ? demoRole : null);
            }
        }
    }

    private static async Task EnsureUserAsync(UserManager<IdentityUser> userManager, string email, string password, string? role)
    {
        IdentityUser? user = await userManager.FindByEmailAsync(email);
        if (user == null)
        {
            user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
            IdentityResult result = await userManager.CreateAsync(user, password);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException("Cannot create " + email + ": " + result.Errors.First().Description);
            }
        }
        if (role != null && !await userManager.IsInRoleAsync(user, role))
        {
            await userManager.AddToRoleAsync(user, role);
        }
    }
}
