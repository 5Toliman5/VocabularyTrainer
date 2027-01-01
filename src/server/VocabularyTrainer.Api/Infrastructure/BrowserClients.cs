namespace VocabularyTrainer.Api.Infrastructure;

/// <summary>Lets web clients served from the listed origins call the API. With none listed, no browser may.</summary>
internal static class BrowserClients
{
	private const string OriginsKey = "Cors:AllowedOrigins";

	public static void AddBrowserClients(this IServiceCollection services, IConfiguration configuration)
	{
		var origins = configuration.GetSection(OriginsKey).Get<string[]>() ?? [];

		// Tokens travel in a header, so no cookies are allowed across origins.
		services.AddCors(options => options.AddDefaultPolicy(policy =>
			policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));
	}

	public static void UseBrowserClients(this IApplicationBuilder app) => app.UseCors();
}
