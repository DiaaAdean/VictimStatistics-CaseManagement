using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VictimStatistics.Data;
using VictimStatistics.Services;

namespace VictimStatistics
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Add services to the container.
            var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
            if (!SqlConnectionTargetParser.TryParse(connectionString, out _, out var connectionError))
            {
                throw new InvalidOperationException(
                    SqlConnectionTargetParser.GetSafeErrorMessage(connectionError));
            }

            builder.Services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlServer(connectionString));
            builder.Services.AddDatabaseDeveloperPageExceptionFilter();

            builder.Services.AddDefaultIdentity<IdentityUser>(options => options.SignIn.RequireConfirmedAccount = true)
                .AddRoles<IdentityRole>()
                .AddEntityFrameworkStores<ApplicationDbContext>();
            builder.Services.ConfigureApplicationCookie(options =>
            {
                options.Events.OnRedirectToLogin = context =>
                    RedirectAjaxRequest(context, StatusCodes.Status401Unauthorized);
                options.Events.OnRedirectToAccessDenied = context =>
                    RedirectAjaxRequest(context, StatusCodes.Status403Forbidden);
            });
            builder.Services.AddControllersWithViews();

            builder.Services.AddScoped<IVictimService, VictimService>();
            // تسجيل الخدمة في حاوية الاعتماديات
            builder.Services.AddScoped<IMissingService, MissingService>();
                builder.Services.AddScoped<IPrisonerService, PrisonerService>();
            builder.Services.AddScoped<IAdminService, AdminService>();
            var app = builder.Build();

            // Configure the HTTP request pipeline.
            if (app.Environment.IsDevelopment())
            {
                app.UseMigrationsEndPoint();
            }
            else
            {
                app.UseExceptionHandler("/Home/Error");
                // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
                app.UseHsts();
            }

            app.UseHttpsRedirection();
            app.UseStaticFiles();

            app.UseRouting();

            app.UseAuthentication();
            app.UseAuthorization();

            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Register}/{action=CheckIdentity}/");
            app.MapRazorPages();

            app.Run();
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
