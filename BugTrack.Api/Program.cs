using BugTrack.Api.Data;
using BugTrack.Api.Entities;
using BugTrack.Api.Services;
using BugTrack.Api.Authorization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    WebRootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot")
});

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddControllers();
builder.Services.AddScoped<ILoginService, LoginService>();
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<IUserProfileService, UserProfileService>();
builder.Services.AddScoped<DeveloperDashboardService>();
builder.Services.AddScoped<DeveloperTicketService>();
builder.Services.AddScoped<TeamChatService>();
builder.Services.AddScoped<ProjectTicketService>();
builder.Services.AddScoped<ProjectQueryService>();
builder.Services.AddScoped<ProjectReservationService>();
builder.Services.AddScoped<ProjectService>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<TeamQueryService>();
builder.Services.AddScoped<TeamMembershipService>();
builder.Services.AddScoped<IAdminDashboardService, AdminDashboardService>();
builder.Services.AddScoped<IAuthorizationHandler, AdminAuthorizationHandler>();
builder.Services.AddScoped<IAdminProjectQueryService, AdminProjectQueryService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IRegistrationInvitationService, RegistrationInvitationService>();
builder.Services.AddScoped<IAccountDeactivationService, AccountDeactivationService>();
builder.Services.AddScoped<ActiveAccountCookieValidator>();
builder.Services.AddScoped<TicketFixService>();
builder.Services.AddScoped<DeadlineProposalService>();

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Events.OnValidatePrincipal = context => context.HttpContext.RequestServices
            .GetRequiredService<ActiveAccountCookieValidator>()
            .ValidateAsync(context);
        options.LoginPath = "/autoriztion/autorization.html";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Events.OnRedirectToLogin = context =>
        {
            if (context.Request.Path.StartsWithSegments("/api"))
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            else
                context.Response.Redirect(context.RedirectUri);

            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(AdminRequirement.PolicyName, policy => policy
        .RequireAuthenticatedUser()
        .AddRequirements(new AdminRequirement()));
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    context.Database.Migrate();

    if (app.Environment.IsDevelopment())
    {
        var adminLogin = app.Configuration["DevelopmentAdmin:Login"]?.Trim();
        var adminName = app.Configuration["DevelopmentAdmin:Name"]?.Trim();
        var adminPassword = app.Configuration["DevelopmentAdmin:Password"];

        if (!string.IsNullOrWhiteSpace(adminLogin)
            && !string.IsNullOrWhiteSpace(adminName)
            && !string.IsNullOrWhiteSpace(adminPassword))
        {
            var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
            DevelopmentDataSeeder.SeedAdmin(
                context, passwordHasher, adminLogin, adminName, adminPassword);
        }
    }

    var testPassword = app.Configuration["LocalTestUserPassword"];

    if (app.Environment.IsDevelopment() && !string.IsNullOrEmpty(testPassword))
    {
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();

        if (!context.Users.Any(user => user.Login == "test-qa"))
        {
            var qa = new QA { Login = "test-qa", Name = "ТестовыйQA", PasswordHash = "" };
            qa.PasswordHash = passwordHasher.HashPassword(qa, testPassword);

            context.Users.Add(qa);
            context.SaveChanges();
        }

        if (app.Configuration.GetValue<bool>("SeedDeveloperTeam"))
        {
            DevelopmentDataSeeder.SeedDeveloperTeam(context, passwordHasher, testPassword);
            DevelopmentDataSeeder.SeedFreeDevelopers(context, passwordHasher, testPassword);
        }
    }
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
