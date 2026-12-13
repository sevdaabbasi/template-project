using BuildingBlocks.Application.Data;
using BuildingBlocks.Infrastructure.Modules;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Modules.Chat.Application.Abstractions;
using Modules.Chat.Infrastructure.Persistence;
using Modules.Chat.Infrastructure.Services;

namespace Modules.Chat.Infrastructure;

public class ChatModule : IModule
{
    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Database")
            ?? "Host=localhost;Port=5432;Database=cs_mobil_db;Username=postgres;Password=postgres";

        services.AddDbContext<ChatDbContext>((sp, options) =>
        {
            options.UseNpgsql(connectionString, npgsqlOptions =>
            {
                npgsqlOptions.MigrationsHistoryTable("__EFMigrationsHistory", "chat");
            });
        });

        services.AddScoped<IChatDbContext>(sp => sp.GetRequiredService<ChatDbContext>());
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<ChatDbContext>());
        services.AddScoped<IFirestoreChatSyncService, FirestoreChatSyncService>();

        var appAssembly = typeof(IChatDbContext).Assembly;
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(appAssembly));
        services.AddValidatorsFromAssembly(appAssembly);
    }

    public void UseModule(IApplicationBuilder app)
    {
        using var scope = app.ApplicationServices.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ChatDbContext>();
        try
        {
            db.Database.EnsureCreated();
        }
        catch (Exception ex)
        {
            var logger = scope.ServiceProvider.GetService<ILogger<ChatModule>>();
            logger?.LogError(ex, "Chat modülü veritabanı başlatılırken hata oluştu: {Message}", ex.Message);
        }
    }
}
