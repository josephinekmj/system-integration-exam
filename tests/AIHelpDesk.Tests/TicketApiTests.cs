using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using AIHelpDesk.Api.Controllers;
using AIHelpDesk.Api.Models;
using AIHelpDesk.Api.Processing;
using AIHelpDesk.Contracts.Enums;
using AIHelpDesk.Contracts.Messages;
using AIHelpDesk.Contracts.Tickets;
using AIHelpDesk.Api.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AIHelpDesk.Tests;

public class TicketApiTests : IAsyncLifetime
{
    private readonly string databaseDirectory = Path.Combine(Path.GetTempPath(), $"ai-helpdesk-tests-{Guid.NewGuid():N}");
    private readonly JsonSerializerOptions jsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
    private WebApplication app = null!;
    private HttpClient client = null!;

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(databaseDirectory);
        var databasePath = Path.Combine(databaseDirectory, "tickets.db");
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<IAiJobPublisher, RecordingPublisher>();
        builder.Services.AddDbContext<AIHelpDeskDBContext>(options =>
            options.UseSqlite($"Data Source={databasePath};Pooling=False"));
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(AIHelpDeskController).Assembly)
            .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        app = builder.Build();
        app.MapControllers();
        await app.StartAsync();

        using var scope = app.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AIHelpDeskDBContext>().Database.EnsureCreatedAsync();
        client = app.GetTestClient();
    }

    public async Task DisposeAsync()
    {
        client?.Dispose();
        if (app is not null)
        {
            await app.DisposeAsync();
        }
        if (Directory.Exists(databaseDirectory))
        {
            Directory.Delete(databaseDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task CreateTicket_WithoutUserId_ReturnsBadRequest()
    {
        var request = new { message = "I cannot sign in to my account." };

        using var response = await client.PostAsJsonAsync("/api/tickets", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(body.RootElement.GetProperty("errors").TryGetProperty("UserId", out _));
    }

    [Fact]
    public async Task CreateTicket_WithMaximumLengthMessage_ReturnsTicketId()
    {
        const string description = "The application disconnects while I am working, and I need help recovering my changes. ";
        var message = string.Concat(Enumerable.Repeat(description, 50))[..4000];
        var request = new CreateTicketRequest { UserId = "long-ticket-user", Message = message };

        using var response = await client.PostAsJsonAsync("/api/tickets", request);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var ticket = await response.Content.ReadFromJsonAsync<TicketCreatedResponse>(jsonOptions);
        Assert.NotNull(ticket);
        Assert.NotEqual(Guid.Empty, ticket.TicketId);
        Assert.Equal(AiJobStatus.Queued, ticket.Status);
        using var getResponse = await client.GetAsync($"/api/tickets/{ticket.TicketId}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var savedTicket = await getResponse.Content.ReadFromJsonAsync<TicketStatusResponse>(jsonOptions);
        Assert.NotNull(savedTicket);
        Assert.Equal(message, savedTicket.Message);
    }

    [Fact]
    public async Task CreateTicket_WithLongMultiIssueDescription_PreservesCompleteMessage()
    {
        const string message = """
            Subject: Intermittent sign-in failures, missing attachments and delayed notifications

            Environment: Windows 11, browser version 143, company VPN and two-factor authentication.
            The problem started after yesterday's password reset. A second device on the same
            account works on the office network, but fails when connected through the VPN.

            Reproduction: Sign in, open an existing support ticket, attach a PDF report and submit
            a comment. The page sometimes redirects to sign-in. After signing in again, the comment
            is present but its attachment is missing. Refreshing the page twice can display the
            attachment without its filename. Opening it then produces an HTTP 403 response.

            Observations: At 08:15 the sign-in request returned 401; at 08:17 a retry succeeded.
            At 08:22 the attachment request returned 403, while the ticket itself still loaded.
            Two notification emails arrived at 09:05 for the same comment, but neither contained
            the attachment. Another ticket created before the password reset is unaffected.

            Already tried: Cleared cookies and browser cache, restarted the browser, signed out
            on both devices, tested a private window, reconnected the VPN and retried with a
            smaller PDF. A colleague can download the original file but cannot reproduce the
            sign-in issue. Please do not remove the existing ticket or its earlier comments.

            Impact and questions: Three colleagues are waiting for the report before approving
            a change. Is the expired session related to the attachment permission, or are these
            separate incidents? Please preserve both observations, check for duplicate messages
            and provide a workaround that does not require disabling two-factor authentication.
            """;
        Assert.InRange(message.Length, 1000, 4000);

        using var response = await client.PostAsJsonAsync("/api/tickets", new CreateTicketRequest
        {
            UserId = "complex-ticket-user", Message = message
        });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var ticket = await response.Content.ReadFromJsonAsync<TicketCreatedResponse>(jsonOptions);
        Assert.NotNull(ticket);
        Assert.NotEqual(Guid.Empty, ticket.TicketId);
        var savedTicket = await client.GetFromJsonAsync<TicketStatusResponse>($"/api/tickets/{ticket.TicketId}", jsonOptions);
        Assert.NotNull(savedTicket);
        Assert.Equal(ticket.JobId, savedTicket.JobId);
        Assert.Equal(message, savedTicket.Message);
        var publisher = Assert.IsType<RecordingPublisher>(app.Services.GetRequiredService<IAiJobPublisher>());
        var published = Assert.Single(publisher.Messages);
        Assert.Equal(ticket.TicketId, published.TicketId);
        Assert.Equal(message, published.Message);
    }

    [Fact]
    public async Task CreateTicket_WithTenConcurrentUsers_ReturnsUniqueRetrievableTickets()
    {
        var requests = Enumerable.Range(1, 10)
            .Select(number => new CreateTicketRequest
            {
                UserId = $"concurrent-user-{number}",
                Message = $"Please help user {number} access their account."
            });

        var tickets = await Task.WhenAll(requests.Select(async request =>
        {
            using var response = await client.PostAsJsonAsync("/api/tickets", request);
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
            var ticket = await response.Content.ReadFromJsonAsync<TicketCreatedResponse>(jsonOptions);
            Assert.NotNull(ticket);
            Assert.NotEqual(Guid.Empty, ticket.TicketId);
            Assert.Equal(AiJobStatus.Queued, ticket.Status);
            return (ticket, request.Message);
        }));

        Assert.Equal(10, tickets.Select(item => item.ticket.TicketId).Distinct().Count());
        foreach (var (ticket, message) in tickets)
        {
            using var response = await client.GetAsync($"/api/tickets/{ticket.TicketId}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var savedTicket = await response.Content.ReadFromJsonAsync<TicketStatusResponse>(jsonOptions);
            Assert.NotNull(savedTicket);
            Assert.Equal(ticket.TicketId, savedTicket.TicketId);
            Assert.Equal(ticket.JobId, savedTicket.JobId);
            Assert.Equal(message, savedTicket.Message);
            Assert.Equal(AiJobStatus.Queued, savedTicket.Status);
        }
    }

    

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StoreTicket_WithDuplicateId_RejectsDuplicateAndPreservesOriginal(bool identicalPayload)
    {
        var request = new CreateTicketRequest
        {
            UserId = "original-user", Message = "Keep this original ticket unchanged."
        };
        using var response = await client.PostAsJsonAsync("/api/tickets", request);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var original = await response.Content.ReadFromJsonAsync<TicketCreatedResponse>(jsonOptions);
        Assert.NotNull(original);

        using (var duplicateScope = app.Services.CreateScope())
        {
            var database = duplicateScope.ServiceProvider.GetRequiredService<AIHelpDeskDBContext>();
            var duplicate = new SupportTicket
            {
                Id = original.TicketId,
                UserId = identicalPayload ? request.UserId : "different-user",
                Message = identicalPayload ? request.Message : "Do not overwrite the original ticket.",
                CreatedAt = DateTime.UtcNow
            };
            database.Tickets.Add(duplicate);
            database.AiJobs.Add(new AiJob
            {
                Id = Guid.NewGuid(), TicketId = original.TicketId, Ticket = duplicate,
                Status = AiJobStatus.Queued, CreatedAt = DateTime.UtcNow
            });

            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync());
            var constraint = Assert.IsType<SqliteException>(exception.InnerException);
            Assert.Equal(1555, constraint.SqliteExtendedErrorCode);
        }

        var savedTicket = await client.GetFromJsonAsync<TicketStatusResponse>($"/api/tickets/{original.TicketId}", jsonOptions);
        Assert.NotNull(savedTicket);
        Assert.Equal(original.JobId, savedTicket.JobId);
        Assert.Equal(request.Message, savedTicket.Message);
        Assert.Equal(AiJobStatus.Queued, savedTicket.Status);
        using var verificationScope = app.Services.CreateScope();
        var verification = verificationScope.ServiceProvider.GetRequiredService<AIHelpDeskDBContext>();
        var storedTicket = await verification.Tickets.AsNoTracking().SingleAsync();
        Assert.Equal(original.TicketId, storedTicket.Id);
        Assert.Equal(request.UserId, storedTicket.UserId);
        var storedJob = await verification.AiJobs.AsNoTracking().SingleAsync();
        Assert.Equal(original.JobId, storedJob.Id);
        Assert.Equal(original.TicketId, storedJob.TicketId);
    }

    private sealed class RecordingPublisher : IAiJobPublisher
    {
        public System.Collections.Concurrent.ConcurrentQueue<AiJobRequested> Messages { get; } = new();

        public Task PublishAsync(AiJobRequested message, CancellationToken cancellationToken)
        {
            Messages.Enqueue(message);
            return Task.CompletedTask;
        }
    }
}