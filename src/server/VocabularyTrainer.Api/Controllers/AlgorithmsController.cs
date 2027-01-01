using Microsoft.AspNetCore.Mvc;
using VocabularyTrainer.Application.Abstractions;
using VocabularyTrainer.Api.Infrastructure;
using AlgorithmInfoResponse = VocabularyTrainer.Api.Contract.Algorithms.AlgorithmInfoResponse;

namespace VocabularyTrainer.Api.Controllers
{
	[Route("api/v1/algorithms")]
	[Route("api/algorithms")]
	public class AlgorithmsController(IApiAlgorithmService service) : BaseApiController
	{
		[HttpGet]
		public IEnumerable<AlgorithmInfoResponse> GetAll()
		{
			var infos = service.GetAll();
			return infos.Select(ApiMappings.ToResponse);
		}
	}
}
