using LotusPlanningApp.Client.Pages;
using LotusPlanningApp.Components;
using LotusPlanningApp.Components.Account;
using LotusPlanningApp.Configuration;
using LotusPlanningApp.Data;
using LotusPlanningApp.Services;
using System.Globalization;
using Application;
using Application.Commands.StaffAssignments;
using Application.Commands.Customers;
using Application.Common;
using Entities;
using Infrastructure.Commands.StaffAssignments;
using Infrastructure.Commands.Customers;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Infrastructure;

var builder = WebApplication.CreateBuilder(args);

var dutchCulture = new CultureInfo("nl-NL");
dutchCulture.DateTimeFormat.ShortDatePattern = "dd-MM-yyyy";
dutchCulture.DateTimeFormat.LongDatePattern = "d";
dutchCulture.DateTimeFormat.ShortTimePattern = "t";
dutchCulture.DateTimeFormat.LongTimePattern = "HH:mm:ss";
dutchCulture.DateTimeFormat.MonthDayPattern = "dd-MM";
CultureInfo.DefaultThreadCurrentCulture = dutchCulture;
CultureInfo.DefaultThreadCurrentUICulture = dutchCulture;

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddInteractiveWebAssemblyComponents()
    .AddAuthenticationStateSerialization();

// Add controllers for API endpoints
builder.Services.AddControllers();

builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<IdentityRedirectManager>();
builder.Services.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();

builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = IdentityConstants.ApplicationScheme;
        options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
    })
    .AddIdentityCookies();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    options.UseSqlServer(connectionString);
    options.ConfigureWarnings(warnings =>
        warnings.Ignore(RelationalEventId.PendingModelChangesWarning));
});

builder.Services.AddDatabaseDeveloperPageExceptionFilter();

builder.Services.AddIdentityCore<ApplicationUser>(options =>
    {
        options.SignIn.RequireConfirmedAccount = false;
        options.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

builder.Services.AddSingleton<IEmailSender<ApplicationUser>, IdentityNoOpEmailSender>();

// Add HttpContextAccessor for accessing HTTP context in Blazor components
builder.Services.AddHttpContextAccessor();

// Register CQRS handlers and application layer services
builder.Services.AddApplicationLayer();

// Register infrastructure services
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<ICalendarService, CalendarService>();
builder.Services.AddScoped<IEventRepository, EventRepository>();
builder.Services.AddScoped<IShiftRepository, ShiftRepository>();
builder.Services.AddScoped<IStaffRepository, StaffRepository>();
builder.Services.AddScoped<IStaffAssignmentRepository, StaffAssignmentRepository>();
builder.Services.AddScoped<ICustomerRepository, CustomerRepository>();

// Register CQRS command handlers for staff assignments (using factory pattern to avoid contravariance issues)
builder.Services.AddScoped(typeof(ICommandHandler<LinkUserToStaffByEmailCommand, bool>), typeof(LinkUserToStaffByEmailCommandHandler));
builder.Services.AddScoped(typeof(ICommandHandler<LinkUserToStaffByIdCommand, bool>), typeof(LinkUserToStaffByIdCommandHandler));
builder.Services.AddScoped(typeof(ICommandHandler<UnlinkUserFromStaffCommand, bool>), typeof(UnlinkUserFromStaffCommandHandler));

// Register CQRS command handlers for customer assignments
builder.Services.AddScoped(typeof(ICommandHandler<LinkUserToCustomerByEmailCommand, bool>), typeof(LinkUserToCustomerByEmailCommandHandler));

// Register command dispatcher
builder.Services.AddScoped<ICommandDispatcher, CommandDispatcher>();

// Register UI services
builder.Services.AddScoped<ICustomerService, CustomerService>();

// Register Blazor Bootstrap
builder.Services.AddBlazorBootstrap();

builder.Services.Configure<EmailOptions>(
    builder.Configuration.GetSection(EmailOptions.SectionName)
);

// Register IOptions<EmailOptions> if you need to inject it directly elsewhere
builder.Services.AddOptions<EmailOptions>().Bind(builder.Configuration.GetSection(EmailOptions.SectionName));
builder.Services.AddOptions<AdminSeedOptions>().Bind(builder.Configuration.GetSection(AdminSeedOptions.SectionName));

var app = builder.Build();

// Apply migrations and seed roles and admin user
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    
    // Apply pending migrations
    try
    {
        var dbContext = services.GetRequiredService<ApplicationDbContext>();
        await dbContext.Database.MigrateAsync();
        Console.WriteLine("Database migrations applied successfully.");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Error applying migrations: {ex.Message}");
        throw;
    }
    
    await SeedRolesAndAdminAsync(services);
    await BackfillStaffForExistingUsersAsync(services);
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseWebAssemblyDebugging();
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found");

app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(LotusPlanningApp.Client._Imports).Assembly);

// Add additional endpoints required by the Identity /Account Razor components.
app.MapAdditionalIdentityEndpoints();

// Map API controllers
app.MapControllers();

app.Use(async (context, next) =>
{
    // Only set cache headers if the response hasn't started yet
    if (!context.Response.HasStarted)
    {
        context.Response.Headers["Cache-control"] = "no-cache, max-age=0, must-revalidate";
    }

    await next();
});

app.Run();

async Task SeedRolesAndAdminAsync(IServiceProvider serviceProvider)
{
    var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();
    var adminSeedOptions = serviceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<AdminSeedOptions>>().Value;
    var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("AdminSeed");

    // Create roles if they don't exist
    string[] roles = { "Admin", "Lotus", "Customer", "FinancialDepartment" };
    foreach (var role in roles)
    {
        if (!await roleManager.RoleExistsAsync(role))
        {
            await roleManager.CreateAsync(new IdentityRole(role));
        }
    }

    if (string.IsNullOrWhiteSpace(adminSeedOptions.Username))
    {
        logger.LogWarning("Admin seed username is not configured. Skipping admin account seeding.");
        return;
    }

    // Create admin user if not exists
    var adminUser = await userManager.FindByEmailAsync(adminSeedOptions.Username);
    if (adminUser == null)
    {
        if (string.IsNullOrWhiteSpace(adminSeedOptions.Password))
        {
            logger.LogWarning("Admin seed password is not configured. Skipping admin account creation.");
            return;
        }

        adminUser = new ApplicationUser
        {
            UserName = adminSeedOptions.Username,
            Email = adminSeedOptions.Username,
            EmailConfirmed = true,
            IsApproved = true, // Admin is automatically approved
            ApprovedAt = new DateTime(2025,1,1),
            RegisteredAt = new DateTime(2025,1,1)
        };
        var result = await userManager.CreateAsync(adminUser, adminSeedOptions.Password);
        if (result.Succeeded)
        {
            await userManager.AddToRoleAsync(adminUser, "Admin");
        }
        else
        {
            logger.LogError("Failed to seed admin account for {AdminUsername}: {Errors}", adminSeedOptions.Username, string.Join("; ", result.Errors.Select(error => error.Description)));
        }
    }
    else if (!adminUser.IsApproved)
    {
        // Ensure existing admin is approved
        adminUser.IsApproved = true;
        adminUser.ApprovedAt = new DateTime(2025,1,1);
        await userManager.UpdateAsync(adminUser);
    }
}

/// <summary>
/// Backfills staff members for existing users who don't have staff links
/// This handles users created before the auto-linking feature was implemented
/// </summary>
async Task BackfillStaffForExistingUsersAsync(IServiceProvider serviceProvider)
{
    var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();
    var commandDispatcher = serviceProvider.GetRequiredService<ICommandDispatcher>();

    // Get all users who don't have a staff link
    var usersWithoutStaff = userManager.Users.Where(u => u.StaffId == null).ToList();

    if (usersWithoutStaff.Count == 0)
        return; // Nothing to backfill

    foreach (var user in usersWithoutStaff)
    {
        if (string.IsNullOrEmpty(user.Email))
            continue;

        // Dispatch the link command which will create a staff member if needed
        var linkCommand = new LinkUserToStaffByEmailCommand(user.Id, user.Email);
        await commandDispatcher.DispatchAsync<LinkUserToStaffByEmailCommand, bool>(linkCommand);
    }
}
