using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Exceptions;
using GekkoSuite.Api.Repositories;

namespace GekkoSuite.Api.Services;

public class RegisterService : IRegisterService
{
    // Face value in dollars for each denomination key a breakdown can use — the server-known list a
    // client-supplied breakdown is re-verified against, never trusted as-is (same "the app computes the
    // money" principle OrderService.CreateOrderAsync already applies to a sale's totals).
    private static readonly Dictionary<string, decimal> DenominationValues = new()
    {
        ["penny"] = 0.01m,
        ["nickel"] = 0.05m,
        ["dime"] = 0.10m,
        ["quarter"] = 0.25m,
        ["bill_1"] = 1.00m,
        ["bill_5"] = 5.00m,
        ["bill_10"] = 10.00m,
        ["bill_20"] = 20.00m,
        ["bill_50"] = 50.00m,
        ["bill_100"] = 100.00m,
    };

    private readonly IRegisterRepository _registerRepository;

    public RegisterService(IRegisterRepository registerRepository)
    {
        _registerRepository = registerRepository;
    }

    /// <inheritdoc />
    public async Task<RegisterSessionDto?> GetCurrentSessionAsync(Guid organizationId, Guid storeId)
    {
        RegisterSessionEntity? session = await _registerRepository.GetOpenSessionAsync(organizationId, storeId);
        return session is null ? null : RegisterSessionDto.FromEntity(session);
    }

    /// <inheritdoc />
    public async Task<RegisterSessionDto> OpenSessionAsync(Guid organizationId, Guid storeId, Guid openedByUserId, OpenRegisterSessionRequest request)
    {
        ValidateBreakdownSum(request.Breakdown, request.OpeningFloat);

        // Service-level check first (clear error message), the unique index on register_session backs
        // this up at the DB layer if two opens somehow race past this check (CLAUDE.md's
        // defense-in-depth pattern).
        RegisterSessionEntity? existingOpenSession = await _registerRepository.GetOpenSessionAsync(organizationId, storeId);
        if (existingOpenSession is not null)
        {
            throw new ConflictException("This store's register is already open.");
        }

        Guid registerSessionId = await _registerRepository.InsertSessionAsync(organizationId, storeId, openedByUserId, request.OpeningFloat, request.Breakdown, DateTimeOffset.UtcNow);
        if (registerSessionId == Guid.Empty)
        {
            throw new ConflictException("This store's register is already open.");
        }

        RegisterSessionEntity? createdSession = await _registerRepository.GetSessionByIdAsync(organizationId, storeId, registerSessionId);
        if (createdSession is null)
        {
            throw new InvalidOperationException($"Register session {registerSessionId} was created but could not be read back.");
        }

        return RegisterSessionDto.FromEntity(createdSession);
    }

    /// <inheritdoc />
    public async Task<RegisterSessionDto> CloseSessionAsync(Guid organizationId, Guid storeId, Guid registerSessionId, Guid closedByUserId, CloseRegisterSessionRequest request)
    {
        ValidateBreakdownSum(request.Breakdown, request.CountedCash);

        RegisterSessionEntity? session = await _registerRepository.GetSessionByIdAsync(organizationId, storeId, registerSessionId);
        if (session is null || session.Status != Enums.RegisterSessionStatus.OPEN)
        {
            throw new ConflictException("This register session is not open.");
        }

        await _registerRepository.CloseSessionAsync(organizationId, storeId, registerSessionId, closedByUserId, request.CountedCash, request.Breakdown, DateTimeOffset.UtcNow);

        RegisterSessionEntity? closedSession = await _registerRepository.GetSessionByIdAsync(organizationId, storeId, registerSessionId);
        if (closedSession is null)
        {
            throw new InvalidOperationException($"Register session {registerSessionId} was closed but could not be read back.");
        }

        return RegisterSessionDto.FromEntity(closedSession);
    }

    /// <inheritdoc />
    public async Task<RegisterSessionSummaryDto?> GetSessionSummaryAsync(Guid organizationId, Guid storeId, Guid registerSessionId)
    {
        RegisterSessionEntity? session = await _registerRepository.GetSessionByIdAsync(organizationId, storeId, registerSessionId);
        if (session is null)
        {
            return null;
        }

        RegisterSessionSummaryEntity summary = await _registerRepository.GetSessionSummaryAsync(organizationId, storeId, registerSessionId);
        return RegisterSessionSummaryDto.FromEntities(session, summary);
    }

    /// <summary>Recomputes a denomination breakdown's total from the server's own known face values and
    /// checks it against the claimed total — a client-supplied total is never trusted as-is.</summary>
    private static void ValidateBreakdownSum(Dictionary<string, int> breakdown, decimal claimedTotal)
    {
        decimal computedTotal = 0m;

        foreach (KeyValuePair<string, int> entry in breakdown)
        {
            if (!DenominationValues.TryGetValue(entry.Key, out decimal faceValue))
            {
                throw new BadRequestException($"'{entry.Key}' is not a recognized denomination.");
            }

            if (entry.Value < 0)
            {
                throw new BadRequestException($"'{entry.Key}' count can't be negative.");
            }

            computedTotal += faceValue * entry.Value;
        }

        if (computedTotal != claimedTotal)
        {
            throw new BadRequestException($"The denomination breakdown sums to {computedTotal:C}, not the stated {claimedTotal:C}.");
        }
    }
}
