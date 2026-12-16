using Microsoft.EntityFrameworkCore;
using AIHelpDesk.Api.Models;

namespace Data.AIHelpDeskDBContext;

public class AIHelpDeskDBContext : DbContext
{
    public AIHelpDeskDBContext(DbContextOptions<AIHelpDeskDBContext> options)
    : base(options)
    {
    }

    public DbSet<SupportTicket> Tickets => Set<SupportTicket>();
    public DbSet<AiJob> AiJobs => Set<AiJob>();
    
}