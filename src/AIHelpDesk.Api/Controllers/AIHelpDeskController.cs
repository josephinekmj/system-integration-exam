using System.Diagnostics;
using AIHelpDesk.Api.Models;
using AIHelpDesk.Contracts;
using AIHelpDesk.Contracts.Tickets;
using Data.AIHelpDeskDBContext;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AIHelpDesk.Api.Controllers;

[ApiController]
[Route("api/tickets")]
public class AIHelpDeskController : ControllerBase
{
    private readonly AIHelpDeskDBContext _db;
    private readonly ILogger<AIHelpDeskController> _logger;

    public AIHelpDeskController(AIHelpDeskDBContext db, ILogger<AIHelpDeskController> logger)
    {
        _db = db;
        _logger = logger;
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

        // TODO (RabbitMQ): publish AiJobRequested here, so the worker can process the job.

        _logger.LogInformation(
            "Ticket {TicketId} created with AI job {JobId} in {ElapsedMs} ms",
            ticket.Id, job.Id, stopwatch.ElapsedMilliseconds);

        return AcceptedAtAction(
            nameof(GetTicket),
            new { id = ticket.Id },
            new TicketCreatedResponse(ticket.Id, job.Id, job.Status));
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
            job.Classification, job.DraftReply, job.ErrorReason));
    }
}