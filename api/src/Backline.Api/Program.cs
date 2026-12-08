using System.Text.Json;
using System.Text.Json.Serialization;
using Backline.Api.Features.Media;
using Backline.Api.Infrastructure;
using Backline.Api.Infrastructure.Auth;
using Backline.Api.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Backline");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("Connection string 'Backline' is missing.");
}

builder.Services.AddDbContext<BacklineDbContext>(options =>
{
    options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention();
});

builder.Services.AddOptions<BacklineOptions>()
  .Bind(builder.Configuration.GetSection(BacklineOptions.SectionName))
  .Validate(options => options.Paging.MaxPageSize >= 1 && options.Paging.MaxPageSize <= 500, "MaxPageSize must be between 1 and 500.")
  .Validate(options => options.Paging.DefaultPageSize >= 1 && options.Paging.DefaultPageSize <= options.Paging.MaxPageSize, "DefaultPageSize must be between 1 and MaxPageSize.")
  .ValidateOnStart();

builder.Services.AddHealthChecks().AddDbContextCheck<BacklineDbContext>(nameof(BacklineDbContext));
builder.Services.AddAuthentication().AddJwtBearer(options => options.MapInboundClaims = false);
builder.Services.AddAuthorization();
builder.Services.AddProblemDetails();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter<MediaFormat>(JsonNamingPolicy.CamelCase)));
builder.Services.AddValidation();
builder.Services.AddHttpContextAccessor();
builder.Services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecuritySchemeTransformer>());

var app = builder.Build();

if (app.Services.GetRequiredService<IOptions<BacklineOptions>>().Value.Database.MigrateOnStartup)
{
    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<BacklineDbContext>();
    dbContext.Database.Migrate();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = ex => ex is BadHttpRequestException bad
        ? bad.StatusCode
        : 500
});
app.UseStatusCodePages();
app.MapGet("/throwaway", async (HttpRequest request, BacklineDbContext conn) =>
{
    var q = request.Query["q"].ToString();
    var command = new NpgsqlCommand("", (NpgsqlConnection)conn.Database.GetDbConnection());
    command.CommandText = "SELECT … WHERE title = '" + q + "'";
    await command.ExecuteScalarAsync();
    return Results.Ok();
});

// Endpoints
app.MapHealthChecks("/health");
app.MapMediaEndpoints();

app.Run();
