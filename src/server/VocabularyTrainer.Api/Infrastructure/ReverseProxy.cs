using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace VocabularyTrainer.Api.Infrastructure;

/// <summary>
/// Takes the client address and scheme from the headers of a trusted reverse proxy, so that limits per address
/// count clients and not the proxy. Loopback is always trusted; a header from any other address is ignored.
/// </summary>
internal static class ReverseProxy
{
	private const string TrustedKey = "ReverseProxy:TrustedProxies";

	public static void AddReverseProxy(this IServiceCollection services, IConfiguration configuration)
	{
		var trusted = configuration.GetSection(TrustedKey).Get<string[]>() ?? [];

		services.Configure<ForwardedHeadersOptions>(options =>
		{
			options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

			foreach (var entry in trusted)
			{
				if (IPAddress.TryParse(entry, out var address))
				{
					options.KnownProxies.Add(address);
				}
				else if (System.Net.IPNetwork.TryParse(entry, out var network))
				{
					options.KnownIPNetworks.Add(network);
				}
				else
				{
					throw new InvalidOperationException($"'{entry}' in {TrustedKey} is neither an IP address nor a network.");
				}
			}
		});
	}
}
