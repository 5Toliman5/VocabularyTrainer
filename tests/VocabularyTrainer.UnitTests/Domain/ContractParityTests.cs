using System.Reflection;
using global::Common;
using ClientModels = VocabularyTrainer.Client.Core.Models;
using Contracts = VocabularyTrainer.Api.Contract;
using DomainModels = VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.UnitTests.DomainTests;

// The layers declare their own copies of wire values; the numbers are what travels between them.
public class ContractParityTests
{
	private static Dictionary<string, int> Values<T>() where T : struct, Enum =>
		Enum.GetValues<T>().ToDictionary(value => value.ToString(), value => Convert.ToInt32(value));

	[Fact]
	public void ReviewGrades_Match()
	{
		Assert.Equal(Values<DomainModels.ReviewGrade>(), Values<Contracts.Words.ReviewGrade>());
		Assert.Equal(Values<DomainModels.ReviewGrade>(), Values<ClientModels.ReviewGrade>());
	}

	[Fact]
	public void TranslationKinds_Match()
	{
		Assert.Equal(Values<DomainModels.TranslationKind>(), Values<Contracts.Words.TranslationKind>());
		Assert.Equal(Values<DomainModels.TranslationKind>(), Values<ClientModels.TranslationKind>());
	}

	[Fact]
	public void SortOptions_Match()
	{
		Assert.Equal(Values<DomainModels.WordSortBy>(), Values<Contracts.Words.WordSortBy>());
		Assert.Equal(Values<DomainModels.WordSortBy>(), Values<ClientModels.WordSortBy>());
	}

	[Fact]
	public void AlgorithmCosts_Match()
	{
		Assert.Equal(Values<DomainModels.AlgorithmCost>(), Values<Contracts.Algorithms.AlgorithmCost>());
		Assert.Equal(Values<DomainModels.AlgorithmCost>(), Values<ClientModels.AlgorithmCost>());
	}

	[Fact]
	public void VerificationPurposes_ExposedOnTheWireMatchDomain()
	{
		var domain = Values<VocabularyTrainer.Domain.Models.Auth.VerificationPurpose>();

		foreach (var (name, value) in Values<Contracts.Auth.VerificationPurpose>())
		{
			Assert.Equal(domain[name], value);
		}
	}

	[Fact]
	public void StringConstants_Match()
	{
		Assert.Equal(Constants(typeof(DomainModels.AlgorithmCodes)), Constants(typeof(ClientModels.AlgorithmCodes)));
		Assert.Equal(
			Constants(typeof(VocabularyTrainer.Domain.Models.Auth.IdentityProviders)),
			Constants(typeof(ClientModels.Auth.IdentityProviders)));
		Assert.Equal(DomainModels.AlgorithmCodes.Default, new Contracts.Dictionaries.AddDictionaryRequest("n", null).AlgorithmCode);
		Assert.Equal(DomainModels.WordConstants.DefaultCandidateBatchSize, ClientModels.WordConstants.DefaultCandidateBatchSize);
		Assert.Equal(DomainModels.WordConstants.UnknownLanguage, ClientModels.WordConstants.UnknownLanguage);
	}

	[Fact]
	public void ErrorCodes_AreUnique()
	{
		var codes = typeof(ErrorCodes).GetNestedTypes().SelectMany(type => Constants(type).Values).ToList();

		Assert.NotEmpty(codes);
		Assert.Equal(codes.Count, codes.Distinct().Count());
	}

	private static Dictionary<string, string> Constants(Type type) =>
		type.GetFields(BindingFlags.Public | BindingFlags.Static)
			.Where(field => field.IsLiteral)
			.ToDictionary(field => field.Name, field => (string)field.GetRawConstantValue()!);
}
