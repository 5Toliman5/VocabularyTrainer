using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using Common.Wrappers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
using VocabularyTrainer.Api.Controllers;
using VocabularyTrainer.ApiClient.Pronunciation;
using VocabularyTrainer.Application.Abstractions;
using VocabularyTrainer.Client.Core.Pronunciation;
using VocabularyTrainer.Infrastructure.Pronunciation;

namespace VocabularyTrainer.UnitTests;

public class PronunciationTransportTests
{
	[Fact]
	public async Task MissingConfigurationIsUnavailable()
	{
		var provider = new LocalSpeechProvider(Options.Create(new LocalSpeechOptions()));
		var result = await provider.SynthesizeAsync(1, "hello", "en-US", "af_heart", default);
		Assert.Equal("pronunciation.unavailable", result.ErrorCode);
	}

	[Fact]
	public async Task HttpClientReturnsBinaryAudio()
	{
		var services = new ServiceCollection();
		services.AddScoped(_ => new HttpClient(new FakeHandler()) { BaseAddress = new Uri("https://example.test/") });
		services.AddPronunciationClient();
		using var provider = services.BuildServiceProvider();
		using var scope = provider.CreateScope();
		var client = scope.ServiceProvider.GetRequiredService<IPronunciationClient>();
		var result = await client.GetAsync(4);
		Assert.True(result.Successful);
		Assert.Equal(new byte[] { 1, 2 }, result.Value);
	}

	[Fact]
	public async Task ControllerUsesAuthenticatedSubjectAndDisablesCaching()
	{
		var service = Substitute.For<IApiPronunciationService>();
		service.GetAsync(4, 12, Arg.Any<CancellationToken>()).Returns(Result<byte[]>.Success([1, 2]));
		var context = new DefaultHttpContext();
		context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "12")], "test"));
		var controller = new PronunciationController(service) { ControllerContext = new ControllerContext { HttpContext = context } };
		var result = Assert.IsType<FileContentResult>(await controller.Get(4, default));
		Assert.Equal("audio/wav", result.ContentType);
		Assert.Equal("no-store", context.Response.Headers.CacheControl);
		await service.Received(1).GetAsync(4, 12, Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task PendingResponseIsNotTreatedAsAudio()
	{
		var services = new ServiceCollection();
		services.AddScoped(_ => new HttpClient(new PendingHandler()) { BaseAddress = new Uri("https://example.test/") });
		services.AddPronunciationClient();
		using var root = services.BuildServiceProvider();
		using var scope = root.CreateScope();
		var result = await scope.ServiceProvider.GetRequiredService<IPronunciationClient>().GetAsync(4);
		Assert.False(result.Successful);
		Assert.Equal("pronunciation.pending", result.ErrorCode);
	}

	[Fact]
	public async Task ControllerReturnsAcceptedWithRetryHeader()
	{
		var service = Substitute.For<IApiPronunciationService>();
		service.GetAsync(4, 12, Arg.Any<CancellationToken>())
			.Returns(Result<byte[]>.Failure("pending", ResultErrorKind.Unknown, "pronunciation.pending"));
		var context = new DefaultHttpContext();
		context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "12")], "test"));
		var controller = new PronunciationController(service) { ControllerContext = new ControllerContext { HttpContext = context } };
		var result = Assert.IsType<StatusCodeResult>(await controller.Get(4, default));
		Assert.Equal(202, result.StatusCode);
		Assert.Equal("2", context.Response.Headers.RetryAfter);
		Assert.Equal("no-store", context.Response.Headers.CacheControl);
	}

	[Fact]
	public async Task ProviderUnavailablePreservesProblemCode()
	{
		var services = new ServiceCollection();
		services.AddScoped(_ => new HttpClient(new UnavailableHandler()) { BaseAddress = new Uri("https://example.test/") });
		services.AddPronunciationClient();
		using var root = services.BuildServiceProvider();
		using var scope = root.CreateScope();
		var result = await scope.ServiceProvider.GetRequiredService<IPronunciationClient>().GetAsync(4);
		Assert.False(result.Successful);
		Assert.Equal("pronunciation.unavailable", result.ErrorCode);
	}

	private sealed class UnavailableHandler : HttpMessageHandler
	{
		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			var response = new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
			{
				Content = new StringContent("{\"code\":\"pronunciation.unavailable\",\"detail\":\"Unavailable\"}", System.Text.Encoding.UTF8, "application/problem+json"),
			};
			return Task.FromResult(response);
		}
	}
	private sealed class PendingHandler : HttpMessageHandler
	{
		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Accepted));
		}
	}
	private sealed class FakeHandler : HttpMessageHandler
	{
		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Assert.Equal("/api/v1/words/4/pronunciation", request.RequestUri!.AbsolutePath);
			var content = new ByteArrayContent([1, 2]);
			content.Headers.ContentType = new MediaTypeHeaderValue("audio/wav");
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
		}
	}
}

