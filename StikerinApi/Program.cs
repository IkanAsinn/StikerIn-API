using System.Security.Claims;
using System.Threading.RateLimiting;
using Amazon.Runtime;
using Amazon.S3;
using Dapper;
using StikerinApi.Extensions;
using StikerinApi.Helpers;
using StikerinApi.Interfaces.Repositories;
using StikerinApi.Interfaces.Services;
using StikerinApi.Middlewares;
using StikerinApi.Models.Constants;
using StikerinApi.Models.Options;
using StikerinApi.Models.Responses;
using StikerinApi.Repositories;
using StikerinApi.Services;
using StikerinApi.Workers;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Npgsql;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

// ---------------------------------------------------------------------------
// Global data access settings
// ---------------------------------------------------------------------------

// Lets CommandType.StoredProcedure call PostgreSQL functions that return result sets.
AppContext.SetSwitch(AppSwitches.NpgsqlStoredProcedureCompatMode, true);

// Maps snake_case columns (utc_created_date) to PascalCase properties (UtcCreatedDate).
DefaultTypeMap.MatchNamesWithUnderscores = true;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------
// Options (IOptions<T>). Never inject IConfiguration directly.
// ---------------------------------------------------------------------------

builder.Services
    .AddOptions<DatabaseOptions>()
    .BindConfiguration(ConfigurationSections.Database)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services
    .AddOptions<AuthOptions>()
    .BindConfiguration(ConfigurationSections.Auth)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services
    .AddOptions<QuotaOptions>()
    .BindConfiguration(ConfigurationSections.Quota)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services
    .AddOptions<StorageOptions>()
    .BindConfiguration(ConfigurationSections.Storage)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services
    .AddOptions<CleanupOptions>()
    .BindConfiguration(ConfigurationSections.Cleanup)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services
    .AddOptions<RateLimitOptions>()
    .BindConfiguration(ConfigurationSections.RateLimit)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services
    .AddOptions<OpenTelemetryOptions>()
    .BindConfiguration(ConfigurationSections.OpenTelemetry)
    .ValidateDataAnnotations()
    .ValidateOnStart();

// ---------------------------------------------------------------------------
// Database (PostgreSQL)
// ---------------------------------------------------------------------------

// One shared data source (connection pool) for the Dapper repositories.
builder.Services.AddSingleton<NpgsqlDataSource>(serviceProvider =>
{
    DatabaseOptions databaseOptions = serviceProvider.GetRequiredService<IOptions<DatabaseOptions>>().Value;
    ILoggerFactory loggerFactory = serviceProvider.GetRequiredService<ILoggerFactory>();

    NpgsqlDataSourceBuilder dataSourceBuilder = new NpgsqlDataSourceBuilder(databaseOptions.ConnectionString);
    dataSourceBuilder.UseLoggerFactory(loggerFactory);

    return dataSourceBuilder.Build();
});

// ---------------------------------------------------------------------------
// File storage (SeaweedFS through its S3 API)
// ---------------------------------------------------------------------------

// Internal client: the API talks to SeaweedFS over the Docker network.
builder.Services.AddKeyedSingleton<IAmazonS3>(StorageConstants.InternalClientKey, (serviceProvider, key) =>
{
    StorageOptions storageOptions = serviceProvider.GetRequiredService<IOptions<StorageOptions>>().Value;

    return CreateS3Client(storageOptions, storageOptions.ServiceUrl);
});

// Public client: only signs URLs for phones, with the host they reach SeaweedFS on.
builder.Services.AddKeyedSingleton<IAmazonS3>(StorageConstants.PublicClientKey, (serviceProvider, key) =>
{
    StorageOptions storageOptions = serviceProvider.GetRequiredService<IOptions<StorageOptions>>().Value;
    string publicServiceUrl = string.IsNullOrWhiteSpace(storageOptions.PublicServiceUrl)
        ? storageOptions.ServiceUrl
        : storageOptions.PublicServiceUrl;

    return CreateS3Client(storageOptions, publicServiceUrl);
});

// ---------------------------------------------------------------------------
// Authentication (JWT issued by Authentik) & Authorization (RBAC — roles only)
// ---------------------------------------------------------------------------

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();

builder.Services
    .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<AuthOptions>>((bearerOptions, authOptions) =>
    {
        AuthOptions auth = authOptions.Value;

        // Signing keys and the issuer come from Authentik's OpenID Connect discovery document.
        bearerOptions.Authority = auth.Authority;
        bearerOptions.Audience = auth.Audience;
        bearerOptions.RequireHttpsMetadata = auth.RequireHttpsMetadata;

        // Keep the claim names exactly as written in the token ("sub", "roles", ...).
        bearerOptions.MapInboundClaims = false;

        bearerOptions.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = JwtRegisteredClaimNames.Sub,
            RoleClaimType = CustomClaimTypes.Roles
        };

        // Return the standard ApiResponse envelope for 401 and 403.
        bearerOptions.Events = new JwtBearerEvents
        {
            OnChallenge = async context =>
            {
                context.HandleResponse();

                ApiResponse response = ApiResponse.Fail(
                    ErrorMessages.Unauthorized,
                    new List<string>(),
                    context.HttpContext.GetTraceId());

                await HttpResponseHelper.WriteApiResponseAsync(context.Response, StatusCodes.Status401Unauthorized, response);
            },
            OnForbidden = async context =>
            {
                ApiResponse response = ApiResponse.Fail(
                    ErrorMessages.Forbidden,
                    new List<string>(),
                    context.HttpContext.GetTraceId());

                await HttpResponseHelper.WriteApiResponseAsync(context.Response, StatusCodes.Status403Forbidden, response);
            }
        };
    });

builder.Services.AddAuthorization();

// ---------------------------------------------------------------------------
// Rate limiting (fixed window per signed-in user, per IP address otherwise)
// ---------------------------------------------------------------------------

builder.Services.AddRateLimiter(limiterOptions =>
{
    limiterOptions.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
});

builder.Services
    .AddOptions<RateLimiterOptions>()
    .Configure<IOptions<RateLimitOptions>>((limiterOptions, rateLimitOptions) =>
    {
        RateLimitOptions limits = rateLimitOptions.Value;

        limiterOptions.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        {
            // Health checks come from the orchestrator and must never be throttled.
            if (context.Request.Path.StartsWithSegments("/health"))
            {
                return RateLimitPartition.GetNoLimiter(RateLimitPartitions.Unknown);
            }

            return RateLimitPartition.GetFixedWindowLimiter(GetRateLimitPartitionKey(context), partitionKey =>
            {
                return new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limits.PermitLimit,
                    Window = TimeSpan.FromSeconds(limits.WindowSeconds),
                    QueueLimit = 0
                };
            });
        });

        // Return the standard ApiResponse envelope for 429, with Retry-After when known.
        limiterOptions.OnRejected = async (context, cancellationToken) =>
        {
            if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan retryAfter))
            {
                context.HttpContext.Response.Headers[HttpHeaders.RetryAfter] = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
            }

            ApiResponse response = ApiResponse.Fail(
                ErrorMessages.TooManyRequests,
                new List<string>(),
                context.HttpContext.GetTraceId());

            await HttpResponseHelper.WriteApiResponseAsync(context.HttpContext.Response, StatusCodes.Status429TooManyRequests, response);
        };
    });

// ---------------------------------------------------------------------------
// OpenTelemetry (traces, metrics and logs exported over OTLP)
// ---------------------------------------------------------------------------

builder.Services
    .AddOptions<OtlpExporterOptions>()
    .Configure<IOptions<OpenTelemetryOptions>>((exporterOptions, telemetryOptions) =>
    {
        exporterOptions.Endpoint = new Uri(telemetryOptions.Value.Endpoint);
        exporterOptions.Protocol = OtlpExportProtocol.Grpc;
    });

builder.Services
    .AddOpenTelemetry()
    .ConfigureResource(resource =>
    {
        resource.AddService(serviceName: builder.Environment.ApplicationName);
    })
    .WithTracing(tracing =>
    {
        tracing
            .AddAspNetCoreInstrumentation()
            .AddHttpClientInstrumentation()
            .AddNpgsql()
            .AddOtlpExporter();
    })
    .WithMetrics(metrics =>
    {
        metrics
            .AddAspNetCoreInstrumentation()
            .AddHttpClientInstrumentation()
            .AddRuntimeInstrumentation()
            .AddMeter(TelemetryConstants.NpgsqlMeterName)
            .AddOtlpExporter();
    })
    .WithLogging(
        logging =>
        {
            logging.AddOtlpExporter();
        },
        loggerOptions =>
        {
            loggerOptions.IncludeFormattedMessage = true;
            loggerOptions.IncludeScopes = true;
        });

// ---------------------------------------------------------------------------
// API (controllers, validation response, OpenAPI, health checks)
// ---------------------------------------------------------------------------

builder.Services
    .AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        // Return the standard ApiResponse envelope for model validation errors.
        options.InvalidModelStateResponseFactory = context =>
        {
            IReadOnlyList<string> errors = ModelStateHelper.GetErrors(context.ModelState);

            ApiResponse response = ApiResponse.Fail(
                ErrorMessages.ValidationFailed,
                errors,
                context.HttpContext.GetTraceId());

            return new BadRequestObjectResult(response);
        };
    });

builder.Services.AddHealthChecks();
builder.Services.AddSingleton(TimeProvider.System);

// The API runs behind one reverse proxy (Traefik in Dokploy), which appends the client address to
// X-Forwarded-For. Only that last entry is used (ForwardLimit 1), so a client cannot fake its address,
// e.g. to get its own rate limit bucket. The proxy's address is not fixed, so no proxy list is kept.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// ---------------------------------------------------------------------------
// OpenAPI + Swagger UI (Development only)
// ---------------------------------------------------------------------------

if (builder.Environment.IsDevelopment())
{
    builder.Services.AddOpenApi(ApiDocumentation.DocumentName, options =>
    {
        // Adds the JWT bearer scheme so Swagger UI shows the "Authorize" button.
        options.AddDocumentTransformer((document, context, cancellationToken) =>
        {
            OpenApiSecurityScheme bearerScheme = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = ApiDocumentation.BearerScheme,
                BearerFormat = ApiDocumentation.BearerFormat,
                Description = ApiDocumentation.BearerDescription
            };

            document.Info.Title = ApiDocumentation.DocumentTitle;
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
            document.Components.SecuritySchemes[ApiDocumentation.BearerSchemeName] = bearerScheme;

            OpenApiSecuritySchemeReference bearerReference = new OpenApiSecuritySchemeReference(
                ApiDocumentation.BearerSchemeName,
                document);

            OpenApiSecurityRequirement bearerRequirement = new OpenApiSecurityRequirement
            {
                [bearerReference] = new List<string>()
            };

            document.Security ??= new List<OpenApiSecurityRequirement>();
            document.Security.Add(bearerRequirement);

            return Task.CompletedTask;
        });
    });
}

// ---------------------------------------------------------------------------
// Repositories
// ---------------------------------------------------------------------------

builder.Services.AddScoped<IDatabaseScriptRepository, DatabaseScriptRepository>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IPackRepository, PackRepository>();
builder.Services.AddScoped<IFileRepository, FileRepository>();
builder.Services.AddScoped<IStorageDeletionRepository, StorageDeletionRepository>();

// ---------------------------------------------------------------------------
// Services
// ---------------------------------------------------------------------------

builder.Services.AddScoped<IDatabaseScriptService, DatabaseScriptService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IPackService, PackService>();
builder.Services.AddScoped<IFileStorageService, S3FileStorageService>();
builder.Services.AddScoped<IFileService, FileService>();
builder.Services.AddScoped<IFileCleanupService, FileCleanupService>();

// ---------------------------------------------------------------------------
// Workers (background services; their rules live in the services they call)
// ---------------------------------------------------------------------------

builder.Services.AddHostedService<FileCleanupWorker>();

// ---------------------------------------------------------------------------
// HTTP pipeline
// ---------------------------------------------------------------------------

WebApplication app = builder.Build();

// First, so everything after it sees the client's address instead of the proxy's.
app.UseForwardedHeaders();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi("/openapi/{documentName}.json");

    app.UseSwaggerUI(options =>
    {
        options.RoutePrefix = "swagger";
        options.SwaggerEndpoint("/openapi/v1.json", ApiDocumentation.SwaggerUiDocumentLabel);
        options.EnablePersistAuthorization();
    });
}

app.UseAuthentication();

// After authentication, so requests are counted per user.
app.UseRateLimiter();

app.UseAuthorization();

// After authorization, so only requests that passed the role check create a local user.
app.UseMiddleware<CurrentUserMiddleware>();

app.MapControllers();
app.MapHealthChecks("/health");

// Before RunAsync, so neither a request nor a worker sees a database that is behind the code.
if (app.Services.GetRequiredService<IOptions<DatabaseOptions>>().Value.ApplyScriptsOnStartup)
{
    await using AsyncServiceScope scope = app.Services.CreateAsyncScope();
    IDatabaseScriptService databaseScriptService = scope.ServiceProvider.GetRequiredService<IDatabaseScriptService>();

    await databaseScriptService.ApplyPendingAsync(app.Lifetime.ApplicationStopping);
}

await app.RunAsync();

// One rate limit bucket per signed-in user ("sub" claim), otherwise one per remote IP address.
static string GetRateLimitPartitionKey(HttpContext context)
{
    string? subject = context.User.FindFirstValue(JwtRegisteredClaimNames.Sub);

    if (!string.IsNullOrEmpty(subject))
    {
        return string.Format(RateLimitPartitions.UserFormat, subject);
    }

    string? remoteIpAddress = context.Connection.RemoteIpAddress?.ToString();

    if (!string.IsNullOrEmpty(remoteIpAddress))
    {
        return string.Format(RateLimitPartitions.IpFormat, remoteIpAddress);
    }

    return RateLimitPartitions.Unknown;
}

// SeaweedFS speaks the S3 API with path-style URLs (http://host/bucket/key). Checksums are only sent
// when an operation requires them, because S3-compatible servers do not all support the newer ones.
static AmazonS3Client CreateS3Client(StorageOptions storageOptions, string serviceUrl)
{
    AmazonS3Config config = new AmazonS3Config
    {
        ServiceURL = serviceUrl,
        ForcePathStyle = true,
        AuthenticationRegion = storageOptions.Region,
        RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
        ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED
    };

    BasicAWSCredentials credentials = new BasicAWSCredentials(storageOptions.AccessKey, storageOptions.SecretKey);

    return new AmazonS3Client(credentials, config);
}
