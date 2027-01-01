using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VocabularyTrainer.Domain.Models.Auth;
using VocabularyTrainer.Domain.Services;
using VocabularyTrainer.Infrastructure;
using VocabularyTrainer.Infrastructure.Email;

namespace VocabularyTrainer.UnitTests.InfrastructureTests;

public class SmtpEmailSenderTests
{
	// Just enough SMTP for one delivery; returns everything the client sent.
	private static async Task<string> ServeAsync(TcpListener listener)
	{
		using var connection = await listener.AcceptTcpClientAsync();
		var stream = connection.GetStream();
		using var reader = new StreamReader(stream, Encoding.UTF8);
		await using var writer = new StreamWriter(stream, new UTF8Encoding(false)) { NewLine = "\r\n", AutoFlush = true };
		var received = new StringBuilder();
		var inData = false;

		await writer.WriteLineAsync("220 test");

		while (await reader.ReadLineAsync() is { } line)
		{
			received.AppendLine(line);

			if (inData)
			{
				if (line != ".") continue;

				inData = false;
				await writer.WriteLineAsync("250 ok");
			}
			else if (line.StartsWith("EHLO", StringComparison.Ordinal))
			{
				await writer.WriteLineAsync("250-test");
				await writer.WriteLineAsync("250 AUTH PLAIN");
			}
			else if (line.StartsWith("AUTH", StringComparison.Ordinal))
			{
				await writer.WriteLineAsync("235 ok");
			}
			else if (line == "DATA")
			{
				inData = true;
				await writer.WriteLineAsync("354 go");
			}
			else if (line == "QUIT")
			{
				await writer.WriteLineAsync("221 bye");
				break;
			}
			else
			{
				await writer.WriteLineAsync("250 ok");
			}
		}

		return received.ToString();
	}

	[Theory]
	[InlineData(null, SmtpSecurity.None)]
	[InlineData("relay-user", SmtpSecurity.None)]
	[InlineData(null, SmtpSecurity.Auto)]
	public async Task Send_DeliversTheMessage(string? userName, SmtpSecurity security)
	{
		using var listener = new TcpListener(IPAddress.Loopback, 0);
		listener.Start();
		var server = ServeAsync(listener);
		var options = new SmtpOptions
		{
			Host = "127.0.0.1",
			Port = ((IPEndPoint)listener.LocalEndpoint).Port,
			Security = security,
			UserName = userName,
			Password = userName is null ? null : "p",
		};
		var sender = new SmtpEmailSender(Options.Create(options), NullLogger<SmtpEmailSender>.Instance);

		await sender.SendAsync(new EmailMessage("to@example.com", "Subject line", "plain body", "<p>html body</p>"));
		var transcript = await server;

		Assert.Contains("RCPT TO:<to@example.com>", transcript);
		Assert.Contains("MAIL FROM:<no-reply@vocabularytrainer.local>", transcript);
		Assert.Contains("Subject: Subject line", transcript);
		Assert.Contains("plain body", transcript);
		Assert.Contains("html body", transcript);
		Assert.Equal(userName is not null, transcript.Contains("AUTH "));
	}

	[Theory]
	[InlineData(SmtpSecurity.StartTls)]
	[InlineData(SmtpSecurity.SslOnConnect)]
	public async Task Send_FailsWhenRequiredEncryptionIsMissing(SmtpSecurity security)
	{
		using var listener = new TcpListener(IPAddress.Loopback, 0);
		listener.Start();
		var server = ServeAsync(listener);
		var options = new SmtpOptions { Host = "127.0.0.1", Port = ((IPEndPoint)listener.LocalEndpoint).Port, Security = security };
		var sender = new SmtpEmailSender(Options.Create(options), NullLogger<SmtpEmailSender>.Instance);

		await Assert.ThrowsAnyAsync<Exception>(() => sender.SendAsync(new EmailMessage("to@example.com", "s", "b", null)));
	}

	[Fact]
	public void AddInfrastructure_BindsSmtpOptions()
	{
		var configuration = new ConfigurationBuilder()
			.AddInMemoryCollection(new Dictionary<string, string?> { ["Smtp:Host"] = "mail.test", ["Smtp:Security"] = "StartTls" })
			.Build();
		var services = new ServiceCollection().AddLogging().AddInfrastructure(configuration);
		using var provider = services.BuildServiceProvider();

		var options = provider.GetRequiredService<IOptions<SmtpOptions>>().Value;

		Assert.Equal(("mail.test", SmtpSecurity.StartTls), (options.Host, options.Security));
		Assert.IsType<SmtpEmailSender>(provider.GetRequiredService<IEmailSender>());
	}
}
