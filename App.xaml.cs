using System;
using System.Diagnostics;
using ManualForge.Data;
using ManualForge.Services;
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
            dbContext.Database.EnsureCreated();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Startup failed: {ex}");
            throw;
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
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = Services.GetRequiredService<MainWindow>();
        MainWindow = _window;
        _window.Title = "ManualForge";
        _window.Activate();
    }
}
