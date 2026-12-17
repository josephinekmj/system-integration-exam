using System.Text.Json;

namespace AIMock.Api.Data;

public class MockAiResponder
{
    public async Task<string> createMockSuccessResponseString(Guid id, string userId, DateTime createdAt, string message)
    {
        var response = new
        {
            id = id,
            userId = userId,
            createdAt = createdAt,
            requestBody = message,
            completedAt = DateTime.Now,
            responseBody = new
            {
                id = Guid.NewGuid(),
                ticketId = Guid.NewGuid(),
                messageId = "message" + Guid.NewGuid(),
                classification = "Technical",
                confidence = 0.9,
                draftReply = "Draft example",
                status = "ReadyForReview"
            }
        };
        return await Task.FromResult(JsonSerializer.Serialize(response));
    }

    public async Task<string> createMockErrorResponseString(Guid id, string userId, DateTime createdAt, string message)
    {
        var response = new
        {
            id = id,
            userId = userId,
            createdAt = createdAt,
            requestBody = message,
            completedAt = DateTime.Now,
            responseBody = new
            {
                id = Guid.NewGuid(),
                ticketId = Guid.NewGuid(),
                messageId = "message" + Guid.NewGuid(),
                classification = "Error",
                status = "ManualHandling"
            }
        };
        return await Task.FromResult(JsonSerializer.Serialize(response));
    }

    public async Task<string> createEmptyMockResponse(Guid id, string userId, DateTime createdAt, string message)
    {
        var response = new
        {
            id = id,
            userId = userId,
            createdAt = createdAt,
            requestBody = message,
            responseBody = new { }
        };
        return await Task.FromResult(JsonSerializer.Serialize(response));
    }
}