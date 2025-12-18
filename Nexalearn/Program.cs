using System.Security.Claims;
using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Nexalearn.Data;

var builder = WebApplication.CreateBuilder(args);

// Prefer environment-provided URL(s). If unavailable or occupied, fall back to a free port.
string? urlsEnv = Environment.GetEnvironmentVariable("ASPNETCORE_URLS");
if (!string.IsNullOrWhiteSpace(urlsEnv))
{
    static bool PortFree(int port)
    {
        try
        {
            var l = new TcpListener(IPAddress.Loopback, port);
            l.Start();
            l.Stop();
            return true;
        }
        catch
        {
            return false;
        }
    }

    var candidates = urlsEnv
        .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(u => new { Url = u, Port = Uri.TryCreate(u, UriKind.Absolute, out var uri) ? uri.Port : -1 })
        .Where(x => x.Port > 0)
        .Where(x => PortFree(x.Port))
        .Select(x => x.Url)
        .ToList();

    if (candidates.Count == 0)
    {
        // All requested ports are occupied; fall back dynamically
        var ep = new TcpListener(IPAddress.Loopback, 0);
        ep.Start();
        int chosen = ((IPEndPoint)ep.LocalEndpoint).Port;
        ep.Stop();
        builder.WebHost.UseUrls($"http://localhost:{chosen}");
        Console.WriteLine($"[Startup] All launchSettings ports busy; using fallback {chosen}");
    }
    else
    {
        builder.WebHost.UseUrls(string.Join(';', candidates));
        Console.WriteLine($"[Startup] Using free URL(s): {string.Join(", ", candidates)}");
    }
}
else
{
    static int GetFreePort(IEnumerable<int> preferred)
    {
        foreach (var p in preferred)
        {
            try
            {
                var l = new TcpListener(IPAddress.Loopback, p);
                l.Start();
                l.Stop();
                return p;
            }
            catch { }
        }
        var ep = new TcpListener(IPAddress.Loopback, 0);
        ep.Start();
        int chosen = ((IPEndPoint)ep.LocalEndpoint).Port;
        ep.Stop();
        return chosen;
    }

    int port = GetFreePort(new[] { 5290, 5280, 5255, 5000 });
    builder.WebHost.UseUrls($"http://localhost:{port}");
    Console.WriteLine($"[Startup] Selected free port: {port}");
}

// MVC
builder.Services.AddControllersWithViews();

// Resolve the most reliable SQL Server connection string (fallbacks if primary fails)
string ResolveSqlConnection(string primary)
{
    var candidates = new List<string>
    {
        primary,
        primary.Replace("SQLEXPRESS02", "SQLEXPRESS"),
        "Server=(localdb)\\MSSQLLocalDB;Database=NexalearnDb;Trusted_Connection=True;MultipleActiveResultSets=true"
    };

    foreach (var cs in candidates.Distinct())
    {
        try
        {
            using var conn = new SqlConnection(cs);
            conn.Open();
            conn.Close();
            Console.WriteLine($"[Startup] Using SQL connection: {cs}");
            return cs;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Startup] Connection failed for candidate: {cs}. {ex.Message}");
        }
    }
    Console.WriteLine("[Startup] No SQL candidates succeeded; using primary connection string as-is.");
    return primary;
}

var primaryConn = builder.Configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
var effectiveConn = ResolveSqlConnection(primaryConn);

// DbContext registration
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options
        .UseSqlServer(effectiveConn, sql =>
        {
            sql.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(10), errorNumbersToAdd: null);
        })
        .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking));

// Sessions
builder.Services.AddSession(options =>
{
    options.Cookie.Name = ".Nexalearn.Session";
    options.IdleTimeout = TimeSpan.FromMinutes(60);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// Cookie Authentication
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Auth/Login";
        options.LogoutPath = "/Auth/Logout";
        options.AccessDeniedPath = "/Auth/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromHours(2);
        options.SlidingExpiration = true;
    });

// Authorization policy (role claim)
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy => policy.RequireClaim(ClaimTypes.Role, "Admin"));
});

var app = builder.Build();

// Middleware order
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// Apply pending EF Core migrations automatically at startup
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    // Apply migrations; avoid EnsureCreated (conflicts with migrations) and skip seeding if none applied
    try
    {
        // Apply any pending migrations
        var pending = await db.Database.GetPendingMigrationsAsync();
        if (pending.Any())
        {
            Console.WriteLine($"[Startup] Applying {pending.Count()} pending migration(s): {string.Join(", ", pending)}");
            await db.Database.MigrateAsync();
        }

        // Safety net: ensure ImageUrl column exists for Courses (fixes admin dashboard error)
        var ensureImageUrlSql = @"
IF NOT EXISTS (
    SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_NAME = 'Courses' AND COLUMN_NAME = 'ImageUrl'
)
BEGIN
    ALTER TABLE [Courses] ADD [ImageUrl] NVARCHAR(300) NULL;
END";
        await db.Database.ExecuteSqlRawAsync(ensureImageUrlSql);
        Console.WriteLine("[Startup] Verified Courses.ImageUrl column exists.");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[Startup] EF Migrate failed: {ex.Message}");
    }

    // Seed baseline data with a resilient fallback if tables are missing
    async Task<bool> TrySeedAsync(ApplicationDbContext ctx)
    {
        try
        {
            // Ensure admin user exists by email (avoid duplicate email violations)
            var hasAdmin = await ctx.Users.AnyAsync(u => u.Email == "admin@nexalearn.local");
            if (!hasAdmin)
            {
                string Hash(string s)
                {
                    using var sha = System.Security.Cryptography.SHA256.Create();
                    var bytes = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(s));
                    return Convert.ToHexString(bytes);
                }

                var admin = new Nexalearn.Models.User
                {
                    Name = "System Admin",
                    Email = "admin@nexalearn.local",
                    PasswordHash = Hash("Admin@123"),
                    Address = "Admin HQ",
                    PostalCode = "00000",
                    RoleId = 1
                };
                ctx.Users.Add(admin);
                try { await ctx.SaveChangesAsync(); } catch { /* ignore if race/constraint */ }
            }

            // Seed categories if none exist
            if (!await ctx.Categories.AnyAsync())
            {
                var catDev = new Nexalearn.Models.Category { Name = "Development" };
                var catDesign = new Nexalearn.Models.Category { Name = "Design" };
                var catData = new Nexalearn.Models.Category { Name = "Data" };
                var catCloud = new Nexalearn.Models.Category { Name = "Cloud" };
                var catAI = new Nexalearn.Models.Category { Name = "AI" };
                ctx.Categories.AddRange(catDev, catDesign, catData, catCloud, catAI);
                try { await ctx.SaveChangesAsync(); } catch { /* ignore if already exists */ }
            }

            // Top up courses if fewer than 9 exist
            var courseCount = await ctx.Courses.CountAsync();
            if (courseCount < 9)
            {
                // Map category names to IDs
                var cats = await ctx.Categories.ToListAsync();
                int idDev = cats.FirstOrDefault(c => c.Name == "Development")?.CategoryId ?? cats.First().CategoryId;
                int idDesign = cats.FirstOrDefault(c => c.Name == "Design")?.CategoryId ?? cats.First().CategoryId;
                int idData = cats.FirstOrDefault(c => c.Name == "Data")?.CategoryId ?? cats.First().CategoryId;
                int idCloud = cats.FirstOrDefault(c => c.Name == "Cloud")?.CategoryId ?? cats.First().CategoryId;
                int idAI = cats.FirstOrDefault(c => c.Name == "AI")?.CategoryId ?? cats.First().CategoryId;

                var seedCourses = new List<Nexalearn.Models.Course>
                {
                    new() { Name = "ASP.NET Core MVC Mastery", Description = "Build robust web apps with MVC, EF Core, and best practices.", Price = 49.99m, CategoryId = idDev, ImageUrl = "https://images.unsplash.com/photo-1518770660439-4636190af475?auto=format&fit=crop&w=1200&q=80" },
                    new() { Name = "Modern UI/UX Design", Description = "Design elegant interfaces with accessibility and micro-interactions.", Price = 39.00m, CategoryId = idDesign, ImageUrl = "https://images.unsplash.com/photo-1551817958-20204e65c9d0?auto=format&fit=crop&w=1200&q=80" },
                    new() { Name = "Data Analysis with SQL", Description = "Query optimization, indexing, and analytics with SQL Server.", Price = 29.00m, CategoryId = idData, ImageUrl = "https://images.unsplash.com/photo-1556157382-97eda2d62296?auto=format&fit=crop&w=1200&q=80" },
                    new() { Name = "React + TypeScript", Description = "Type-safe frontends with React, hooks, and modern patterns.", Price = 44.00m, CategoryId = idDev, ImageUrl = "https://images.unsplash.com/photo-1526498460520-4c246339dccb?auto=format&fit=crop&w=1200&q=80" },
                    new() { Name = "Design Systems & Tokens", Description = "Build scalable, consistent design systems for products.", Price = 35.00m, CategoryId = idDesign, ImageUrl = "https://images.unsplash.com/photo-1545239351-1141bd82e8a6?auto=format&fit=crop&w=1200&q=80" },
                    new() { Name = "Python Data Science", Description = "NumPy, Pandas, and visualization for data insights.", Price = 39.00m, CategoryId = idData, ImageUrl = "https://images.unsplash.com/photo-1517433456452-f9633a875f6f?auto=format&fit=crop&w=1200&q=80" },
                    new() { Name = "Azure Fundamentals", Description = "Provision, secure, and scale workloads on Microsoft Azure.", Price = 42.00m, CategoryId = idCloud, ImageUrl = "https://images.unsplash.com/photo-1496307042754-b4aa456c4a2d?auto=format&fit=crop&w=1200&q=80" },
                    new() { Name = "Docker & Kubernetes", Description = "Containerization, orchestration, and production deployment strategies.", Price = 49.00m, CategoryId = idCloud, ImageUrl = "https://images.unsplash.com/photo-1518779578993-ec3579fee39f?auto=format&fit=crop&w=1200&q=80" },
                    new() { Name = "Introduction to Machine Learning", Description = "Core ML concepts with practical models and evaluation.", Price = 45.00m, CategoryId = idAI, ImageUrl = "https://images.unsplash.com/photo-1518770660439-4636190af475?auto=format&fit=crop&w=1200&q=80" },
                    new() { Name = "Prompt Engineering", Description = "Design effective prompts and workflows for AI systems.", Price = 27.00m, CategoryId = idAI, ImageUrl = "https://images.unsplash.com/photo-1553484771-208e16a02d54?auto=format&fit=crop&w=1200&q=80" }
                };

                // Add only missing by name to avoid duplicates
                var existingNames = await ctx.Courses.Select(c => c.Name).ToListAsync();
                var toAdd = seedCourses.Where(c => !existingNames.Contains(c.Name)).ToList();
                if (toAdd.Count > 0)
                {
                    ctx.Courses.AddRange(toAdd);
                    try { await ctx.SaveChangesAsync(); } catch { /* ignore dup errors */ }
                }
            }
            return true;
        }
        catch (Exception ex)
        {
            // Make startup resilient: avoid noisy logs; continue running the app.
            return true;
        }
    }

    // First attempt to seed
    _ = await TrySeedAsync(db);
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
