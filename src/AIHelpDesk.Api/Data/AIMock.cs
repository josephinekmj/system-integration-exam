using System.Text.Json;
using Microsoft.VisualBasic;

namespace Data.AIMock;

public class AIMock
{
    public async Task<string> createMockSuccessResponseString(string id, string userId, DateTime createdAt, string requestBody)
    {
        var response = new
        {
            id = id,
            userId = userId,
            createdAt = createdAt,
            requestBody = requestBody,
            responseBody = new
            {
                type = "output_text",
                message = "This is a mock response",
                handledAt = DateTime.Now,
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
            createdAt = createdAt,
            requestBody = requestBody,
            responseBody = new
            {
                type = "output_text",
                message = "This is a mock error response",
                handledAt = DateTime.Now,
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
            createdAt = createdAt,
            requestBody = requestBody,
            handledAt = DateTime.Now,
            responseBody = new { }
        };
        return await Task.FromResult(JsonSerializer.Serialize(response));
    }

    public async Task <string> noMoreTokensMockResponse(string id, string userId, DateTime createdAt, string requestBody)
    {
        var response = new
        {
            id = id,
            userId = userId,
            createdAt = createdAt,
            requestBody = requestBody,
            responseBody = new
            {
                type = "no_tokens",
                handledAt = DateTime.Now,
                status = "No tokens available"
            }
        };

        return await Task.FromResult(JsonSerializer.Serialize(response));
    }
}