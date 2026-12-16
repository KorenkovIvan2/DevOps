using Microsoft.EntityFrameworkCore;
using StartDevOps.Data;
using StartDevOps.Services;
using StartDevOps;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// SQLite Database
builder.Services.AddDbContextFactory<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));

// Services
builder.Services.AddScoped<VmService>();
builder.Services.AddScoped<TerminalService>();
builder.Services.AddSingleton<TaskService>();

// Configuration
builder.Services.Configure<VmSettings>(builder.Configuration.GetSection("VmSettings"));

var app = builder.Build();

// Initialize database
using (var scope = app.Services.CreateScope())
{
    var dbFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
    using var db = dbFactory.CreateDbContext();
    db.Database.EnsureCreated();

    // Ensure Tasks table exists for databases created before the Tasks feature
    try
    {
        db.Database.ExecuteSqlRaw(@"CREATE TABLE IF NOT EXISTS ""Tasks"" (
            ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_Tasks"" PRIMARY KEY AUTOINCREMENT,
            ""Title"" TEXT NOT NULL,
            ""Description"" TEXT NOT NULL,
            ""CheckScriptsJson"" TEXT NOT NULL,
            ""CreatedAt"" TEXT NOT NULL
        );");
    }
    catch { }

    // Seed example task ("Создание папки") if no tasks exist
    var taskService = scope.ServiceProvider.GetRequiredService<TaskService>();
    taskService.SeedExampleTaskAsync().GetAwaiter().GetResult();
}

// Create workspace directory
var workspaceDir = builder.Configuration["VmSettings:WorkingDirectory"] ?? "/tmp/vm-workspace";
if (!Directory.Exists(workspaceDir))
{
    Directory.CreateDirectory(workspaceDir);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseAntiforgery();

app.MapRazorComponents<StartDevOps.Components.App>()
    .AddInteractiveServerRenderMode();

app.Run();
