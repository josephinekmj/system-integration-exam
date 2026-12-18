using System.Diagnostics;
using AIHelpDesk.Api.Models;
using AIHelpDesk.Api.Processing;
using AIHelpDesk.Contracts.Enums;
using AIHelpDesk.Contracts.Messages;
using AIHelpDesk.Contracts.Tickets;
using AIHelpDesk.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AIHelpDesk.Api.Controllers;

[ApiController]
[Route("api/tickets")]
public class AIHelpDeskController : ControllerBase
{
    private readonly AIHelpDeskDBContext _db;
    private readonly ILogger<AIHelpDeskController> _logger;
    private readonly IAiJobPublisher _publisher;

    public AIHelpDeskController(AIHelpDeskDBContext db, ILogger<AIHelpDeskController> logger, IAiJobPublisher publisher)
    {
        _db = db;
        _logger = logger;
        _publisher = publisher;
    }

    [HttpPost]
    public async Task<IActionResult> CreateTicket(CreateTicketRequest request, CancellationToken ct)
    {
        var stopwatch = Stopwatch.StartNew();

        var ticket = new SupportTicket
        {
            Id = Guid.NewGuid(),
            UserId = request.UserId,
            Message = request.Message,
            CreatedAt = DateTime.UtcNow
        };

        var job = new AiJob
        {
            Id = Guid.NewGuid(),
            TicketId = ticket.Id,
            Status = AiJobStatus.Queued,
            CreatedAt = DateTime.UtcNow
        };

        _db.Tickets.Add(ticket);
        _db.AiJobs.Add(job);
        await _db.SaveChangesAsync(ct);

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(2));

            await _publisher.PublishAsync(
                new AiJobRequested(job.Id, ticket.Id, ticket.UserId, ticket.Message, job.CreatedAt, job.CreatedAt.AddMinutes(2)),
                timeout.Token);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not queue AI job {JobId}, sending it to manual handling", job.Id);
            job.Status = AiJobStatus.ManualHandling;
            job.ErrorReason = "Queue unavailable";
            await _db.SaveChangesAsync(CancellationToken.None);
        }

        _logger.LogInformation(
            "Ticket {TicketId} created with AI job {JobId} in {ElapsedMs} ms",
            ticket.Id, job.Id, stopwatch.ElapsedMilliseconds);

        return AcceptedAtAction(
            nameof(GetTicket),
            new { id = ticket.Id },
            new TicketCreatedResponse(ticket.Id, job.Id, job.Status));
    }

    [HttpPost("direct")]
    public async Task<IActionResult> CreateTicketDirect(
        CreateTicketRequest request,
        CancellationToken ct,
        [FromServices] AiJobProcessor processor)
    {
        var ticket = new SupportTicket
        {
            Id = Guid.NewGuid(),
            UserId = request.UserId,
            Message = request.Message,
            CreatedAt = DateTime.UtcNow
        };

        var job = new AiJob
        {
            Id = Guid.NewGuid(),
            TicketId = ticket.Id,
            Status = AiJobStatus.Queued,
            CreatedAt = DateTime.UtcNow
        };

        _db.Tickets.Add(ticket);
        _db.AiJobs.Add(job);
        await _db.SaveChangesAsync(ct);

        await processor.ProcessAsync(
            new AiJobRequested(job.Id, ticket.Id, ticket.UserId, ticket.Message, job.CreatedAt, job.CreatedAt.AddMinutes(2)),
            ct);

        return Ok(new TicketCreatedResponse(ticket.Id, job.Id, job.Status));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetTicket(Guid id, CancellationToken ct)
    {
        var ticket = await _db.Tickets
            .AsNoTracking()
            .Include(t => t.AiJob)
            .FirstOrDefaultAsync(t => t.Id == id, ct);

        if (ticket?.AiJob is null)
        {
            _logger.LogWarning("Ticket {TicketId} was not found", id);
            return NotFound();
        }

        var job = ticket.AiJob;

        return Ok(new TicketStatusResponse(
            ticket.Id, job.Id, ticket.Message, job.Status,
            job.Category, job.Confidence, job.DraftReply, job.FailureReason, job.ErrorReason, job.AttemptCount));
    }
}