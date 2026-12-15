using Data.AIMock;
using Microsoft.AspNetCore.Mvc;

namespace Controllers.MockAIController;

[ApiController]
[Route("AIMock/")]
public class AIMockController : ControllerBase
{
    private AIMock aiMock = new AIMock();
    [HttpGet]
    [Route("AIMock/Success")]
    public async Task<string> GetAnswerSuccess(string id, string userId, DateTime createdAt, string requestBody)
    {
        var response = aiMock.createMockSuccessResponseString(id, userId, createdAt, requestBody);

        return await response;
    }

    [HttpGet]
    [Route("AIMock/Error")]
    public async Task<string> GetAnswerError(string id, string userId, DateTime createdAt, string requestBody)
    {
        var response = aiMock.createMockErrorResponseString(id, userId, createdAt, requestBody);

        return await response;
    }

    [HttpGet]
    [Route("AIMock/Empty")]
    public async Task<string> GetAnswerEmpty(string id, string userId, DateTime createdAt, string requestBody)
    {
        var response = aiMock.createEmptyMockResponse(id, userId, createdAt, requestBody);

        return await response;
    }


}