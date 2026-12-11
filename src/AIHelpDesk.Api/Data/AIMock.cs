using System.Text.Json;
using Microsoft.VisualBasic;

namespace Data.AIMock;

public class AIMock
{
    public async Task<string> createMockSuccessResponseString(string id, DateTime createdAt, string requestBody)
    {
        var response = new
        {
            id = id,
            createdAt = createdAt,
            requestBody = requestBody,
            responseBody = new
            {
                message = "This is a mock response",
                status = "success"
            }
        };
        return await Task.FromResult(JsonSerializer.Serialize(response));
    }

    public async Task<string> createMockErrorResponseString(string id, DateTime createdAt, string requestBody)
    {
        var response = new
        {
            id = id,
            createdAt = createdAt,
            requestBody = requestBody,
            responseBody = new
            {
                message = "This is a mock error response",
                status = "error"
            }
        };
        return await Task.FromResult(JsonSerializer.Serialize(response));
    }

    public async Task<string> createEmptyMockResponse(string id, DateTime createdAt, string requestBody)
    {
        var response = new
        {
            id = id,
            createdAt = createdAt,
            requestBody = requestBody,
            responseBody = new { }
        };
        return await Task.FromResult(JsonSerializer.Serialize(response));
    }

    public async Task <string> noMoreTokensMockResponse(string id, DateTime createdAt, string requestBody)
    {
        var response = new
        {
            id = id,
            createdAt = createdAt,
            requestBody = requestBody,
            responseBody = new
            {
                status = "No tokens available"
            }
        };

        return await Task.FromResult(JsonSerializer.Serialize(response));
    }
}