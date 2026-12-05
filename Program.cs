using Microsoft.AspNetCore.HttpOverrides;
using DocumentFormat.OpenXml.Office2016.Drawing.ChartDrawing;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VictimStatistics.Data;
using VictimStatistics.Services;

namespace VictimStatistics
{
    public class Program
    {
        // ✅ تغيير 1: void → async Task لدعم await في Seed
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
            if (!SqlConnectionTargetParser.TryParse(connectionString, out _, out var connectionError))
            {
               throw new InvalidOperationException(
                   SqlConnectionTargetParser.GetSafeErrorMessage(connectionError));
            }

            builder.Services.AddDbContext<ApplicationDbContext>(options =>
               options.UseSqlServer(connectionString));

            builder.Services.AddDatabaseDeveloperPageExceptionFilter();

            // ✅ تغيير 2: إضافة Roles + إعدادات Lockout + تعطيل RequireConfirmedAccount
            builder.Services
               .AddDefaultIdentity<IdentityUser>(options =>
               {
                   options.SignIn.RequireConfirmedAccount = false; // ✅ تغيير 3

                   // Lockout – حماية Brute Force
                    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                    options.Lockout.MaxFailedAccessAttempts = 5;
                    options.Lockout.AllowedForNewUsers = true;

                    // متطلبات كلمة المرور
                    options.Password.RequireDigit = true;
                    options.Password.RequireLowercase = false;
                    options.Password.RequireUppercase = false;
                    options.Password.RequireNonAlphanumeric = false;
                    options.Password.RequiredLength = 8;
                })
                .AddRoles<IdentityRole>()                           // ✅ تغيير 2
                .AddEntityFrameworkStores<ApplicationDbContext>();

            builder.Services.ConfigureApplicationCookie(options =>
            {
                options.LoginPath = "/Account/Login";
                options.AccessDeniedPath = "/Account/Login";
                options.Cookie.HttpOnly = true;
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.Cookie.Name = "VictimStats.Auth";
                options.ExpireTimeSpan = TimeSpan.FromHours(2);
                options.SlidingExpiration = true;
                options.Events.OnRedirectToLogin = context =>
                    RedirectAjaxRequest(context, StatusCodes.Status401Unauthorized);
                options.Events.OnRedirectToAccessDenied = context =>
                    RedirectAjaxRequest(context, StatusCodes.Status403Forbidden);
            });

            builder.Services.AddControllersWithViews();
            builder.Services.AddScoped<IVictimService, VictimService>();
            builder.Services.AddScoped<IMissingService, MissingService>();
            builder.Services.AddScoped<IPrisonerService, PrisonerService>();
            builder.Services.AddScoped<IAdminService, AdminService>();

            var app = builder.Build();

            // ✅ تغيير 5: Seed حساب الأدمن تلقائياً
            if (!builder.Configuration.GetValue<bool>("Diagnostics:SkipIdentitySeed", true))
            {
                using (var scope = app.Services.CreateScope())
                {
                    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
                    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

                    var adminPassword = builder.Configuration["AdminSeed:Password"];
                    if (string.IsNullOrWhiteSpace(adminPassword))
                        throw new InvalidOperationException("Identity seeding requires AdminSeed:Password to be configured.");

                    if (!await roleManager.RoleExistsAsync("Admin"))
                        await roleManager.CreateAsync(new IdentityRole("Admin"));

                    const string adminUsername = "admin";

                    var adminUser = await userManager.FindByNameAsync(adminUsername);
                    if (adminUser == null)
                    {
                        adminUser = new IdentityUser
                        {
                            UserName = adminUsername,
                            Email = "admin@victimstats.local",
                            EmailConfirmed = true
                        };
                        var result = await userManager.CreateAsync(adminUser, adminPassword);
                        if (result.Succeeded)
                            await userManager.AddToRoleAsync(adminUser, "Admin");
                    }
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

            if (!builder.Configuration.GetValue<bool>("Diagnostics:SkipHttpsRedirection"))
            {
                app.UseHttpsRedirection();
            }
            app.UseStaticFiles();


            app.Use(async (context, next) =>
            {
                context.Response.Headers["Content-Security-Policy"] =
                    "default-src 'self'; " +
                    "script-src 'self' 'unsafe-eval' 'unsafe-inline' https://cdn.jsdelivr.net; " +
                    "script-src-elem 'self' 'unsafe-eval' 'unsafe-inline' https://cdn.jsdelivr.net; " +
                    "style-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net https://fonts.googleapis.com; " +
                    "font-src 'self' https://fonts.gstatic.com https://cdn.jsdelivr.net data:; " +
                    "img-src 'self' data: https://cdn.jsdelivr.net; " +
                    "connect-src 'self' https://cdn.jsdelivr.net;";
                await next();
            });
            app.UseRouting();

            app.UseAuthentication();
            app.UseAuthorization();

            app.MapControllerRoute(
                name: "admin",
                pattern: "Admin",
                defaults: new { controller = "Admin", action = "Index" });
            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Register}/{action=CheckIdentity}/");
            //app.MapRazorPages();

            await app.RunAsync();
        }

        private static Task RedirectAjaxRequest(
            Microsoft.AspNetCore.Authentication.RedirectContext<Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationOptions> context,
            int statusCode)
        {
            if (string.Equals(
                context.Request.Headers["X-Requested-With"],
                "XMLHttpRequest",
                StringComparison.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = statusCode;
                return Task.CompletedTask;
            }

            context.Response.Redirect(context.RedirectUri);
            return Task.CompletedTask;
        }
    }
}