using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;

public interface IRegisterRepository
{
    /// <summary>
    /// Finds the store's currently OPEN register session, or null if none is open.
    /// </summary>
    public Task<RegisterSessionEntity?> GetOpenSessionAsync(Guid organizationId, Guid storeId);

    /// <summary>
    /// Finds one register session by id at the given store, or null if not found.
    /// </summary>
    public Task<RegisterSessionEntity?> GetSessionByIdAsync(Guid organizationId, Guid storeId, Guid registerSessionId);

    /// <summary>
    /// Opens a new register session for the store. The unique index on (store_id) WHERE status = 'OPEN'
    /// is the real backstop against two sessions being open at once; this can still race and throw a
    /// Postgres unique-violation, which the service layer maps to a clear ConflictException.
    /// </summary>
    public Task<Guid> InsertSessionAsync(Guid organizationId, Guid storeId, Guid? openedByUserId, decimal openingFloat, Dictionary<string, int> breakdown, DateTimeOffset now);

    /// <summary>
    /// Closes an OPEN register session: stamps the counted total/breakdown, who closed it, and when.
    /// </summary>
    public Task CloseSessionAsync(Guid organizationId, Guid storeId, Guid registerSessionId, Guid? closedByUserId, decimal countedCash, Dictionary<string, int> breakdown, DateTimeOffset now);

    /// <summary>
    /// Summarizes a register session: cash/card totals and transaction count from the store's
    /// sales_order rows created at or after the session opened (and, once closed, before it closed),
    /// plus the full receipt list.
    /// </summary>
    public Task<RegisterSessionSummaryEntity> GetSessionSummaryAsync(Guid organizationId, Guid storeId, Guid registerSessionId);
}
