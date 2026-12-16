using System.Text.Json;

namespace Data.AIMock;

public class AIMock
{
    public async Task<string> createMockSuccessResponseString(string id, string userId, DateTime createdAt, string requestBody)
    {
        var response = new
        {
            id = id,
            userId = userId,
            messageid = "message" + Guid.NewGuid(),
            createdAt = createdAt,
            requestBody = requestBody,
            handledAt = DateTime.Now,
            responseBody = new
            {
                type = "output_text",
                classification = "Technical",
                confidence = 0.9,
                message = "Draft example",
                status = "success"
            }
        };
        return await Task.FromResult(JsonSerializer.Serialize(response));
    }

    public async Task<string> createMockErrorResponseString(string id, string userId, DateTime createdAt, string requestBody)
    {
        var response = new
        {
            id = id,
            userId = userId,
            messageid = "message" + Guid.NewGuid(),
            createdAt = createdAt,
            requestBody = requestBody,
            handledAt = DateTime.Now,
            responseBody = new
            {
                type = "error_text",
                classification = "Pending",
                message = "There was a error",
                status = "error"
            }
        };
        return await Task.FromResult(JsonSerializer.Serialize(response));
    }

    public async Task<string> createEmptyMockResponse(string id, string userId, DateTime createdAt, string requestBody)
    {
        var response = new
        {
            id = id,
            userId = userId,
            messageid = "message" + Guid.NewGuid(),
            createdAt = createdAt,
            requestBody = requestBody,
            responseBody = new { }
        };
        return await Task.FromResult(JsonSerializer.Serialize(response));
    }
}