using System.Text;
using Dapper;
using StikerinApi.Data;
using StikerinApi.Extensions;
using StikerinApi.Helpers;
using StikerinApi.Interfaces.Repositories;
using StikerinApi.Interfaces.Services;
using StikerinApi.Middlewares;
using StikerinApi.Models.Constants;
using StikerinApi.Models.Entities;
using StikerinApi.Models.Options;
using StikerinApi.Models.Responses;
using StikerinApi.Repositories;
using StikerinApi.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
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
    .AddOptions<JwtOptions>()
    .BindConfiguration(ConfigurationSections.Jwt)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services
    .AddOptions<OpenTelemetryOptions>()
    .BindConfiguration(ConfigurationSections.OpenTelemetry)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services
    .AddOptions<IdentitySeedOptions>()
    .BindConfiguration(ConfigurationSections.IdentitySeed);

// ---------------------------------------------------------------------------
// Database (PostgreSQL)
// ---------------------------------------------------------------------------

// One shared data source (connection pool) for Dapper repositories and EF Core Identity.
builder.Services.AddSingleton<NpgsqlDataSource>(serviceProvider =>
{
    DatabaseOptions databaseOptions = serviceProvider.GetRequiredService<IOptions<DatabaseOptions>>().Value;
    ILoggerFactory loggerFactory = serviceProvider.GetRequiredService<ILoggerFactory>();

    NpgsqlDataSourceBuilder dataSourceBuilder = new NpgsqlDataSourceBuilder(databaseOptions.ConnectionString);
    dataSourceBuilder.UseLoggerFactory(loggerFactory);

    return dataSourceBuilder.Build();
});

builder.Services.AddDbContext<ApplicationDbContext>((serviceProvider, options) =>
{
    NpgsqlDataSource dataSource = serviceProvider.GetRequiredService<NpgsqlDataSource>();

    options.UseNpgsql(dataSource);
});

// ---------------------------------------------------------------------------
// Identity (EF Core Identity, no cookies — JWT only)
// ---------------------------------------------------------------------------

builder.Services
    .AddIdentityCore<ApplicationUser>(options =>
    {
        options.User.RequireUniqueEmail = true;

        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = true;

        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddRoles<ApplicationRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

// ---------------------------------------------------------------------------
// Authentication (JWT) & Authorization (RBAC — roles only)
// ---------------------------------------------------------------------------

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();

builder.Services
    .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>>((bearerOptions, jwtOptions) =>
    {
        JwtOptions jwt = jwtOptions.Value;

        // Keep the claim names exactly as written in the token ("sub", "role", ...).
        bearerOptions.MapInboundClaims = false;

        bearerOptions.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = JwtRegisteredClaimNames.Email,
            RoleClaimType = CustomClaimTypes.Role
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

builder.Services.AddScoped<IProductRepository, ProductRepository>();

// ---------------------------------------------------------------------------
// Services
// ---------------------------------------------------------------------------

builder.Services.AddScoped<IIdentityService, IdentityService>();
builder.Services.AddScoped<IProductService, ProductService>();

// ---------------------------------------------------------------------------
// HTTP pipeline
// ---------------------------------------------------------------------------

WebApplication app = builder.Build();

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
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");

// Design-time tools (dotnet ef) build the host too; never touch the database from them.
if (!EF.IsDesignTime)
{
    await app.InitializeDatabaseAsync();
}

await app.RunAsync();
