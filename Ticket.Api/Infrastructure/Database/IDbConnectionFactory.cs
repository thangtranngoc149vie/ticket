using System.Data.Common;

namespace Ticket.Api.Infrastructure.Database;

public interface IDbConnectionFactory
{
    Task<DbConnection> CreateOpenConnectionAsync(CancellationToken cancellationToken);
}
