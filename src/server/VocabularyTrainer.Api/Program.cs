using Microsoft.OpenApi.Extensions;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.Swagger;
using VocabularyTrainer.Api.Infrastructure;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.DataAccess.SqlServer;
using System.Reflection;
using Microsoft.OpenApi.Models;
using VocabularyTrainer.Application;
using VocabularyTrainer.Api.Infrastructure.Auth;
using VocabularyTrainer.Api.Middleware;
using VocabularyTrainer.Application.Services.Algorithms;
using VocabularyTrainer.Infrastructure;
using VocabularyTrainer.Api.Infrastructure.Pronunciation;

var builder = WebApplication.CreateBuilder(args);

var exportPath = args is ["--export-openapi", var path]
	? path
	: null;
var connectionString = builder.Configuration.GetConnectionString("Default");

if (exportPath is null)
{
	if (string.IsNullOrWhiteSpace(connectionString))
	{
		throw new InvalidOperationException(
			"Connection string 'Default' is not configured. Set it with " +
			"'dotnet user-secrets set ConnectionStrings:Default \"...\" --project src/server/VocabularyTrainer.Api' " +
			"or the ConnectionStrings__Default environment variable."
		);
	}

	builder.Services.AddSqlServerDataAccess(connectionString);
	builder.Services.AddApplication();
	builder.Services.AddPronunciationApplication();
	builder.Services.AddHostedService<PronunciationHostedService>();
	builder.Services.AddHostedService<PronunciationCleanupHostedService>();
	builder.Services.AddInfrastructure(builder.Configuration);
	builder.Services.AddApiAuthentication(builder.Configuration);
	builder.Services.AddReverseProxy(builder.Configuration);
	builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");
}

builder.Services.AddControllers(options => options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true)
	.AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new UtcDateTimeConverter()));
builder.Services.AddBrowserClients(builder.Configuration);
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = ApiErrors.Customize);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
	options.DocInclusionPredicate((version, api) => api.RelativePath?.StartsWith($"api/{version}/") == true);
	options.MapType<DictionaryScope>(() => new OpenApiSchema { Type = "string", Description = "all or a positive dictionary id" });
	options.OperationFilter<ApiOperationFilter>();
	options.OperationFilter<PronunciationOperationFilter>();
	options.SchemaFilter<ContractSchemaFilter>();
	options.DocumentFilter<OpenResponseSchemasFilter>();
	options.SupportNonNullableReferenceTypes();
	options.DescribeAllParametersInCamelCase();

	options.SwaggerDoc("v1", new() { Title = "VocabularyTrainer API", Version = "v1" });

	var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
	options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, xmlFile));

	var bearerScheme = new OpenApiSecurityScheme
	{
		Type = SecuritySchemeType.Http,
		Scheme = "bearer",
		BearerFormat = "JWT",
		Description = "Access token from POST api/v1/auth/login.",
		Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" },
	};

	options.AddSecurityDefinition("Bearer", bearerScheme);
});

var app = builder.Build();

if (exportPath is not null)
{
	app.MapControllers();

	var provider = app.Services.GetRequiredService<ISwaggerProvider>();
	var document = provider.GetSwagger("v1");

	await File.WriteAllTextAsync(exportPath, document.SerializeAsJson(OpenApiSpecVersion.OpenApi3_0));
	return;
}

await using (var scope = app.Services.CreateAsyncScope())
{
	await scope.ServiceProvider.GetRequiredService<AlgorithmsSeeder>().SeedAsync();
}

// First, so that everything below sees the client behind the proxy.
app.UseForwardedHeaders();

// Outermost, so that error responses of the middleware below are localized too.
app.UseRequestLocalization(RequestLanguage.Options());

// Before the error handler, so that a browser can read error responses too.
app.UseBrowserClients();

app.UseMiddleware<GlobalExceptionHandlerMiddleware>();

app.UseStatusCodePages();
if (app.Environment.IsDevelopment())
{
	app.UseSwagger();
	app.UseSwaggerUI();
}

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks(DatabaseHealthCheck.Path).AllowAnonymous();

app.Run();
