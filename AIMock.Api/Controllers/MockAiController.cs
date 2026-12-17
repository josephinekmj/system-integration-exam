using MockAi = AIMock.Api.Data.AIMock;
using Microsoft.AspNetCore.Mvc;

namespace Controllers.MockAIController;

[ApiController]
[Route("AIMock/")]
public class AIMockController : ControllerBase
{
    private MockAi aiMock = new MockAi();
    [HttpGet]
    [Route("AIMock/Success")]
    public async Task<string> GetAnswerSuccess(Guid id, string userId, DateTime createdAt, string requestBody)
    {
        var response = aiMock.createMockSuccessResponseString(id, userId, createdAt, requestBody);

        return await response;
    }

    [HttpGet]
    [Route("AIMock/Error")]
    public async Task<string> GetAnswerError(Guid id, string userId, DateTime createdAt, string requestBody)
    {
        var response = aiMock.createMockErrorResponseString(id, userId, createdAt, requestBody);

        return await response;
    }

    [HttpGet]
    [Route("AIMock/Empty")]
    public async Task<string> GetAnswerEmpty(Guid id, string userId, DateTime createdAt, string requestBody)
    {
        var response = aiMock.createEmptyMockResponse(id, userId, createdAt, requestBody);

        return await response;
    }


}