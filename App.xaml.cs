using System.Diagnostics;
using ManualForge.Core.Data;
using ManualForge.Core.Services;
using ManualForge.ViewModels;
using ManualForge.Views;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;

namespace ManualForge;

public partial class App : Application
{
    private Window? _window;

    public static Window? MainWindow { get; private set; }

    public static IServiceProvider Services { get; private set; } = null!;

    public App()
    {
        InitializeComponent();

        try
        {
            var storagePaths = new StoragePaths();
            storagePaths.EnsureRootDirectoriesCreated();

            var serviceCollection = new ServiceCollection();
            ConfigureServices(serviceCollection, storagePaths);
            Services = serviceCollection.BuildServiceProvider();

            using var scope = Services.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ManualForgeDbContext>();
            InitializeDatabase(dbContext);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Startup failed: {ex}");
            throw;
        }
    }

    private static void InitializeDatabase(ManualForgeDbContext dbContext)
    {
        var connection = dbContext.Database.GetDbConnection();
        connection.Open();

        using (var tableCommand = connection.CreateCommand())
        {
            tableCommand.CommandText =
                "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'Scenarios';";
            bool hasScenarioTable = Convert.ToInt64(tableCommand.ExecuteScalar()) > 0;

            if (hasScenarioTable)
            {
                tableCommand.CommandText = "PRAGMA table_info(Scenarios);";
                bool hasIsTemplate = false;
                bool hasBaseTemplateScenarioId = false;

                using var reader = tableCommand.ExecuteReader();
                while (reader.Read())
                {
                    string columnName = reader.GetString(1);
                    hasIsTemplate |= columnName == "IsTemplate";
                    hasBaseTemplateScenarioId |= columnName == "BaseTemplateScenarioId";
                }

                if (!hasIsTemplate || !hasBaseTemplateScenarioId)
                {
                    throw new InvalidOperationException(
                        "The local ManualForge database is from an older schema. "
                        + "Back it up and reset the local SQLite database before starting the app again."
                    );
                }

                using var historyCommand = connection.CreateCommand();
                historyCommand.CommandText =
                    "CREATE TABLE IF NOT EXISTS \"__EFMigrationsHistory\" "
                    + "(\"MigrationId\" TEXT NOT NULL CONSTRAINT \"PK___EFMigrationsHistory\" PRIMARY KEY, "
                    + "\"ProductVersion\" TEXT NOT NULL);";
                historyCommand.ExecuteNonQuery();

                historyCommand.CommandText =
                    "INSERT OR IGNORE INTO \"__EFMigrationsHistory\" (\"MigrationId\", \"ProductVersion\") "
                    + "VALUES ('20261220074026_InitialTemplateScenarios', '10.0.15');";
                historyCommand.ExecuteNonQuery();
            }
            else
            {
                dbContext.Database.Migrate();
            }
        }

        if (connection.State == System.Data.ConnectionState.Open)
        {
            connection.Close();
        }
    }

    private static void ConfigureServices(IServiceCollection services, StoragePaths storagePaths)
    {
        services.AddSingleton(storagePaths);

        services.AddDbContext<ManualForgeDbContext>(options =>
            options.UseSqlite($"Data Source={storagePaths.DatabasePath}")
        );

        services.AddTransient<MainWindow>();
        services.AddScoped<ManualWorkspaceService>();
        services.AddScoped<ManualWorkspaceService>();
        services.AddTransient<ProjectsViewModel>();
        services.AddTransient<ProjectsPage>();
        services.AddScoped<DocumentationService>();
        services.AddTransient<DocumentationEditorViewModel>();
        services.AddTransient<DocumentationEditorPage>();
        services.AddScoped<IDocumentGenerationService, DocumentGenerationService>();
        services.AddTransient<GenerateManualViewModel>();
        services.AddTransient<GenerateManualPage>();
        services.AddTransient<ScenarioOrderViewModel>();
        services.AddTransient<ScenarioOrderPage>();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = Services.GetRequiredService<MainWindow>();
        MainWindow = _window;
        _window.Title = "ManualForge";
        _window.Activate();
    }
}
