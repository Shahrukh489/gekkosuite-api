using GekkoSuite.Api.Dtos;

namespace GekkoSuite.Api.Services;

public interface IRegisterService
{
    /// <summary>
    /// Returns the store's currently OPEN register session, or null if the register hasn't been opened
    /// today. Drives the Sell-button gate.
    /// </summary>
    Task<RegisterSessionDto?> GetCurrentSessionAsync(Guid organizationId, Guid storeId);

    /// <summary>
    /// Opens a new register session for the store: validates the breakdown sums to the stated opening
    /// float, and that no session is already open. Throws BadRequestException for a breakdown that
    /// doesn't sum, ConflictException if a session is already open.
    /// </summary>
    Task<RegisterSessionDto> OpenSessionAsync(Guid organizationId, Guid storeId, Guid openedByUserId, OpenRegisterSessionRequest request);

    /// <summary>
    /// Closes an OPEN register session: validates the breakdown sums to the counted total. Throws
    /// BadRequestException for a breakdown that doesn't sum, ConflictException if the session isn't
    /// OPEN or doesn't belong to this store.
    /// </summary>
    Task<RegisterSessionDto> CloseSessionAsync(Guid organizationId, Guid storeId, Guid registerSessionId, Guid closedByUserId, CloseRegisterSessionRequest request);

    /// <summary>
    /// The closing-summary report for one register session: cash/card totals, expected cash, variance
    /// (once counted), and every receipt.
    /// </summary>
    Task<RegisterSessionSummaryDto?> GetSessionSummaryAsync(Guid organizationId, Guid storeId, Guid registerSessionId);
}
