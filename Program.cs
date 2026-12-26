using System.Globalization;
using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Amazon.S3;
using DotNetEnv;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Nexodus_Back.API.Endpoints;
using Nexodus_Back.API.Middleware;
using Nexodus_Back.Application.Interfaces;
using Nexodus_Back.Application.Services;
using Nexodus_Back.Application.Validators;
using Nexodus_Back.Core.Interfaces;
using Nexodus_Back.Infrastructure.Configuration;
using Nexodus_Back.Infrastructure.Data;
using Nexodus_Back.Infrastructure.Repositories;
using Nexodus_Back.Infrastructure.Security;
using Nexodus_Back.Infrastructure.Services;
using Npgsql;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

Env.Load();

// Configure Database
var dbPort = int.TryParse(Environment.GetEnvironmentVariable("DB_PORT"), out var parsedPort) && parsedPort > 0
    ? parsedPort
    : 5432;
var connectionString = new NpgsqlConnectionStringBuilder
{
    Host = Environment.GetEnvironmentVariable("DB_HOST") ?? throw new InvalidOperationException("DB_HOST is not set."),
    Database = Environment.GetEnvironmentVariable("DB_NAME") ?? throw new InvalidOperationException("DB_NAME is not set."),
    Username = Environment.GetEnvironmentVariable("DB_USER") ?? throw new InvalidOperationException("DB_USER is not set."),
    Password = Environment.GetEnvironmentVariable("DB_PASS") ?? throw new InvalidOperationException("DB_PASS is not set."),
    Port = dbPort
}.ConnectionString;

builder.Services.AddDbContext<NexodusDbContext>(options =>
    options.UseNpgsql(connectionString, npgsql =>
    {
        npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
        npgsql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorCodesToAdd: null);
    }));

// Strongly-typed options with startup validation
builder.Services.AddOptions<JwtOptions>()
    .Configure(options =>
    {
        options.Secret = Environment.GetEnvironmentVariable("JWT_SECRET") ?? string.Empty;
        options.Issuer = Environment.GetEnvironmentVariable("JWT_ISSUER") ?? string.Empty;
        options.Audience = Environment.GetEnvironmentVariable("JWT_AUDIENCE") ?? string.Empty;
        options.ExpirationMinutes = int.TryParse(Environment.GetEnvironmentVariable("JWT_EXPIRATION_MINUTES"), out var exp) ? exp : 60;
    })
    .ValidateDataAnnotations()
    .Validate(options => Encoding.UTF8.GetByteCount(options.Secret) >= 32, "JWT_SECRET must be at least 32 UTF-8 bytes.")
    .ValidateOnStart();

builder.Services.AddOptions<S3Options>()
    .Configure(options =>
    {
        options.AccessKey = Environment.GetEnvironmentVariable("S3_ACCESS_KEY") ?? string.Empty;
        options.SecretKey = Environment.GetEnvironmentVariable("S3_SECRET_KEY") ?? string.Empty;
        options.ServiceUrl = (Environment.GetEnvironmentVariable("S3_ENDPOINT") ?? string.Empty).Trim();
        options.BucketName = (Environment.GetEnvironmentVariable("S3_BUCKET_NAME") ?? "nexodus").Trim();
        var region = Environment.GetEnvironmentVariable("S3_REGION")?.Trim();
        options.Region = string.IsNullOrWhiteSpace(region) ? "auto" : region;
        var publicUrl = Environment.GetEnvironmentVariable("S3_PUBLIC_URL")?.Trim();
        options.PublicUrl = string.IsNullOrWhiteSpace(publicUrl) ? null : publicUrl.TrimEnd('/');
    })
    .ValidateDataAnnotations()
    .Validate(options =>
    {
        var raw = options.ServiceUrl.Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var normalized = raw.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                         raw.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            ? raw
            : $"https://{raw}";

        return Uri.TryCreate(normalized, UriKind.Absolute, out var uri) &&
               (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }, "S3_ENDPOINT must be a valid HTTP or HTTPS endpoint URL.")
    .Validate(options =>
        string.IsNullOrWhiteSpace(options.PublicUrl) ||
        (Uri.TryCreate(options.PublicUrl, UriKind.Absolute, out var pubUri) &&
         (pubUri.Scheme == Uri.UriSchemeHttp || pubUri.Scheme == Uri.UriSchemeHttps)),
        "S3_PUBLIC_URL must be a valid HTTP or HTTPS URL when specified.")
    .ValidateOnStart();

builder.Services.Configure<GeminiOptions>(options =>
{
    options.ApiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY") ?? string.Empty;
    options.Model = Environment.GetEnvironmentVariable("GEMINI_MODEL") ?? "gemini-3.5-flash-lite";
});

builder.Services.AddOptions<OpenFoodFactsOptions>()
    .Configure(options =>
    {
        options.BaseUrl = Environment.GetEnvironmentVariable("OPEN_FOOD_FACTS_URL") ?? "https://world.openfoodfacts.org/api/v2/product";
        options.UserAgent = Environment.GetEnvironmentVariable("OPEN_FOOD_FACTS_USER_AGENT") ?? "Nexodus-Nutrition/1.0 (contact@nexodus.app)";
    })
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddHttpClient();
builder.Services.AddHttpClient("OpenFoodFacts", client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
});
builder.Services.AddHttpClient("GeminiVision", client =>
{
    client.Timeout = TimeSpan.FromSeconds(45);
});

// Configure JSON options to support String Enums in Minimal APIs
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

// Configure Authentication & Authorization
var jwtSecret = Environment.GetEnvironmentVariable("JWT_SECRET");
if (string.IsNullOrWhiteSpace(jwtSecret) || Encoding.UTF8.GetByteCount(jwtSecret) < 32)
{
    throw new InvalidOperationException("JWT_SECRET must be configured with at least 32 bytes.");
}

var jwtIssuer = Environment.GetEnvironmentVariable("JWT_ISSUER");
var jwtAudience = Environment.GetEnvironmentVariable("JWT_AUDIENCE");
if (string.IsNullOrWhiteSpace(jwtIssuer) || string.IsNullOrWhiteSpace(jwtAudience))
{
    throw new InvalidOperationException("JWT_ISSUER and JWT_AUDIENCE must be configured.");
}

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret))
        };
    });

builder.Services.AddAuthorization();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// Exception Handling & Problem Details
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// Validators
builder.Services.AddValidatorsFromAssemblyContaining<RegisterRequestValidator>();

// S3 / Cloudflare R2 Client Singleton
builder.Services.AddSingleton<IAmazonS3>(sp =>
{
    var s3Options = sp.GetRequiredService<IOptions<S3Options>>().Value;
    return new AmazonS3Client(
        s3Options.AccessKey,
        s3Options.SecretKey,
        S3StorageService.CreateClientConfig(s3Options));
});

// Core & Infrastructure Repositories
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IPasswordHasher, PasswordHasher>();
builder.Services.AddScoped<IJwtProvider, JwtProvider>();
builder.Services.AddScoped<IFinanceRepository, FinanceRepository>();
builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();
builder.Services.AddScoped<ITodoListRepository, TodoListRepository>();
builder.Services.AddScoped<INoteRepository, NoteRepository>();
builder.Services.AddScoped<IExerciseRepository, ExerciseRepository>();
builder.Services.AddScoped<IRoutineRepository, RoutineRepository>();
builder.Services.AddScoped<IWorkoutLogRepository, WorkoutLogRepository>();
builder.Services.AddScoped<IWorkoutSessionRepository, WorkoutSessionRepository>();
builder.Services.AddScoped<IDietTargetRepository, DietTargetRepository>();
builder.Services.AddScoped<IMealRepository, MealRepository>();
builder.Services.AddScoped<IFoodRepository, FoodRepository>();
builder.Services.AddScoped<IWaterLogRepository, WaterLogRepository>();
builder.Services.AddScoped<IFastingRepository, FastingRepository>();
builder.Services.AddScoped<IUserGamificationRepository, UserGamificationRepository>();
builder.Services.AddScoped<IRecipeRepository, RecipeRepository>();
builder.Services.AddScoped<IPantryRepository, PantryRepository>();
builder.Services.AddScoped<IHabitRepository, HabitRepository>();
builder.Services.AddScoped<ICardioRepository, CardioRepository>();
builder.Services.AddScoped<IStorageService, S3StorageService>();

// Application Services
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IFinanceService, FinanceService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<ITodoListService, TodoListService>();
builder.Services.AddScoped<INoteService, NoteService>();
builder.Services.AddScoped<IExerciseService, ExerciseService>();
builder.Services.AddScoped<IRoutineService, RoutineService>();
builder.Services.AddScoped<IRoutineAiService, RoutineAiService>();
builder.Services.AddScoped<IWorkoutLogService, WorkoutLogService>();
builder.Services.AddScoped<IGamificationService, GamificationService>();
builder.Services.AddScoped<IWorkoutSessionService, WorkoutSessionService>();
builder.Services.AddScoped<IDietService, DietService>();
builder.Services.AddScoped<IRecipeService, RecipeService>();
builder.Services.AddScoped<IPantryService, PantryService>();
builder.Services.AddScoped<IRecipeAiService, RecipeAiService>();
builder.Services.AddScoped<IOpenFoodFactsService, OpenFoodFactsService>();
builder.Services.AddScoped<IGeminiVisionService, GeminiVisionService>();
builder.Services.AddScoped<IHabitService, HabitService>();
builder.Services.AddScoped<ICardioService, CardioService>();
builder.Services.AddScoped<ICardioAiService, CardioAiService>();

// Configure CORS with explicit allowed origins (SEC-01)
var configuredOrigins = Environment.GetEnvironmentVariable("ALLOWED_ORIGINS");
var defaultOrigins = new[] { "http://localhost:3000", "http://localhost:5173", "http://127.0.0.1:3000", "http://127.0.0.1:5173" };
var allowedOrigins = !string.IsNullOrWhiteSpace(configuredOrigins)
    ? configuredOrigins.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    : defaultOrigins;

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

// Configure Rate Limiting (SEC-02)
static string GetUserOrIpPartitionKey(HttpContext httpContext, string fallback) =>
    httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier)
    ?? httpContext.User.FindFirstValue("sub")
    ?? httpContext.Connection.RemoteIpAddress?.ToString()
    ?? fallback;

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;

        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter =
                Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
        }

        var problemDetailsService = context.HttpContext.RequestServices.GetService<IProblemDetailsService>();
        if (problemDetailsService != null)
        {
            await problemDetailsService.WriteAsync(new ProblemDetailsContext
            {
                HttpContext = context.HttpContext,
                ProblemDetails = new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Too Many Requests",
                    Detail = "Has superado el límite de peticiones permitido. Intenta de nuevo en unos momentos.",
                    Instance = context.HttpContext.Request.Path
                }
            });
        }
    };

    // Auth endpoints: 10 requests per minute by client IP
    options.AddPolicy("AuthPolicy", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "anonymous_auth",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    // AI endpoints: 10 requests per minute by authenticated user ID or IP
    options.AddPolicy("AiPolicy", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            GetUserOrIpPartitionKey(httpContext, "anonymous_ai"),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    // External API lookup endpoints: 20 requests per minute by user ID or IP
    options.AddPolicy("ExternalApiPolicy", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            GetUserOrIpPartitionKey(httpContext, "anonymous_external"),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    // Bulk write endpoints: 15 requests per minute by user ID or IP
    options.AddPolicy("BulkPolicy", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            GetUserOrIpPartitionKey(httpContext, "anonymous_bulk"),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 15,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

// OpenAPI with Bearer JWT security scheme
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, context, cancellationToken) =>
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = ParameterLocation.Header,
            Description = "Introduce tu token JWT con el formato: Bearer {token}"
        };
        return Task.CompletedTask;
    });

    options.AddOperationTransformer((operation, context, cancellationToken) =>
    {
        var metadata = context.Description.ActionDescriptor.EndpointMetadata;
        var requiresAuth = metadata.OfType<IAuthorizeData>().Any() && !metadata.OfType<IAllowAnonymous>().Any();
        if (requiresAuth)
        {
            operation.Security ??= [];
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", context.Document)] = []
            });
        }
        return Task.CompletedTask;
    });
});

var app = builder.Build();

app.UseForwardedHeaders();

// Security Transport & Content Headers (SEC-07)
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    context.Response.Headers["X-XSS-Protection"] = "0";
    await next();
});

app.UseExceptionHandler();
app.UseStatusCodePages();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference("", options =>
    {
        options.HideSearch = true;
        options.HideModels = true;
        options.HideDarkModeToggle = true;
    });
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseCors("AllowFrontend");

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

// Map Endpoints
app.MapAuthEndpoints();
app.MapFinanceEndpoints();
app.MapCategoryEndpoints();
app.MapUserEndpoints();
app.MapTodoListEndpoints();
app.MapNoteEndpoints();
app.MapExerciseEndpoints();
app.MapRoutineEndpoints();
app.MapWorkoutLogEndpoints();
app.MapWorkoutSessionEndpoints();
app.MapDietEndpoints();
app.MapRecipeEndpoints();
app.MapPantryEndpoints();
app.MapGamificationEndpoints();
app.MapHabitEndpoints();
app.MapCardioEndpoints();

// Apply pending migrations & seed initial data (skipped during EF design-time CLI execution)
if (!Microsoft.EntityFrameworkCore.EF.IsDesignTime)
{
    using var scope = app.Services.CreateScope();
    var context = scope.ServiceProvider.GetRequiredService<NexodusDbContext>();
    var seedCt = app.Lifetime.ApplicationStopping;

    var autoMigrate = !string.Equals(
        Environment.GetEnvironmentVariable("DB_AUTO_MIGRATE"),
        "false",
        StringComparison.OrdinalIgnoreCase);

    if (autoMigrate)
    {
        await context.Database.MigrateAsync(seedCt);
    }

    await DataSeeder.SeedExercisesAsync(context, app.Environment.ContentRootPath, app.Logger, seedCt);
    await DataSeeder.SeedStretchingExercisesAsync(context, app.Environment.ContentRootPath, app.Logger, seedCt);
    await DataSeeder.SeedFoodsAsync(context, app.Logger, seedCt);
    await DataSeeder.SeedFoodCategoriesAsync(context, app.Logger, seedCt);
    await DataSeeder.SeedRecipesAsync(context, app.Logger, seedCt);
}

app.MapGet("/health", () => TypedResults.Ok(new { status = "Healthy", timestamp = DateTime.UtcNow }))
    .WithName("HealthCheck")
    .WithSummary("Comprueba el estado operativo del servicio")
    .WithTags("System");

app.MapGet("/health/ready", async (NexodusDbContext db, CancellationToken ct) =>
{
    var canConnect = await db.Database.CanConnectAsync(ct);
    return canConnect
        ? Results.Ok(new { status = "Ready", database = "Connected", timestamp = DateTime.UtcNow })
        : Results.Problem(
            title: "Service Unavailable",
            detail: "Database connectivity check failed.",
            statusCode: StatusCodes.Status503ServiceUnavailable);
})
    .WithName("ReadinessCheck")
    .WithSummary("Comprueba conectividad con la base de datos")
    .WithTags("System");

app.Run();
