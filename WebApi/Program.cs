using BuildingBlocks.Application.Abstractions;
using BuildingBlocks.Application.Behaviors;
using BuildingBlocks.Infrastructure.Authentication;
using BuildingBlocks.Infrastructure.Exceptions;
using BuildingBlocks.Infrastructure.Firebase;
using BuildingBlocks.Infrastructure.Logging;
using BuildingBlocks.Infrastructure.Messaging;
using BuildingBlocks.Infrastructure.Modules;
using MediatR;
using Microsoft.OpenApi.Models;
using Modules.Identity.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// 1. Temel Servisler & WebApi
builder.Services.AddControllers(options =>
{
    options.Filters.Add(new Microsoft.AspNetCore.Mvc.ProducesAttribute("application/json"));
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddMemoryCache();

// 1.1 CORS Yapılandırması (Frontend Erişimi İçin)
const string frontendCorsPolicy = "FrontendCorsPolicy";
builder.Services.AddCors(options =>
{
    options.AddPolicy(frontendCorsPolicy, policy =>
    {
        var configuredOrigins = builder.Configuration
            .GetSection("Cors:AllowedOrigins")
            .Get<string[]>() ?? ["http://localhost:3000", "http://localhost:5173", "http://localhost:4200"];

        if (builder.Environment.IsDevelopment())
        {
            // Geliştirme ortamında esneklik: Tüm localhost ve yerel IP kökenlerine izin verir
            policy.SetIsOriginAllowed(origin =>
                  {
                      var host = new Uri(origin).Host;
                      return host is "localhost" or "127.0.0.1" || host.StartsWith("192.168.") || host.StartsWith("10.");
                  })
                  .AllowAnyMethod()
                  .AllowAnyHeader()
                  .AllowCredentials();
        }
        else
        {
            policy.WithOrigins(configuredOrigins)
                  .AllowAnyMethod()
                  .AllowAnyHeader()
                  .AllowCredentials();
        }
    });
});

// 2. Token Blacklist & Hata Yönetimi Altyapısı
builder.Services.AddScoped<ITokenBlacklistService, TokenBlacklistService>();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// 3. MediatR Pipeline Davranışları & Event Dispatcher
builder.Services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
builder.Services.AddTransient(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
builder.Services.AddScoped<IEventDispatcher, InMemoryEventDispatcher>();

// 4. Swagger Yapılandırması (JWT Bearer Destekli)
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "CS Mobil API",
        Version = "v1",
        Description = "CS Mobil - Doğa ve Topluluk Deneyimi Platformu Backend Servisleri"
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "JWT Access Token'ınızı buraya girin (Örn: 'ey...') "
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });

    // XML Dokümantasyon Yorumlarını Ekle (Controller ve DTO açıklamaları Swagger'da görünsün)
    var xmlFiles = Directory.GetFiles(AppContext.BaseDirectory, "*.xml");
    foreach (var xmlFile in xmlFiles)
    {
        options.IncludeXmlComments(xmlFile, includeControllerXmlComments: true);
    }
});

builder.Services.AddFirebase(builder.Configuration);

// 5. Modüllerin Otomatik Keşfi ve Kaydı (IdentityModule, EventsModule, ChatModule vb.)
builder.Services.AddModules(
    builder.Configuration,
    typeof(IdentityModule).Assembly,
    typeof(Modules.Events.Infrastructure.EventsModule).Assembly,
    typeof(Modules.Chat.Infrastructure.ChatModule).Assembly
);

var app = builder.Build();

// 6. HTTP Pipeline Yapılandırması
app.UseExceptionHandler();
app.UseMiddleware<CorrelationIdMiddleware>();

if (app.Environment.IsDevelopment() || app.Environment.IsStaging())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "CS Mobil API v1");
        c.RoutePrefix = string.Empty; // Swagger doğrudan ana sayfada açılsın
        c.DisplayRequestDuration();   // İstek sürelerini UI üzerinde göster
        c.EnableDeepLinking();        // Endpoint'lere doğrudan link verilebilmesini sağla
    });
}

app.UseHttpsRedirection();

// CORS Middleware (UseAuthentication öncesinde çağrılmalıdır)
app.UseCors(frontendCorsPolicy);

app.UseAuthentication();
app.UseMiddleware<TokenBlacklistMiddleware>();
app.UseAuthorization();

// 7. Modül Çalışma Zamanı Başlatıcıları
app.UseModules();

app.MapControllers();

app.Run();
