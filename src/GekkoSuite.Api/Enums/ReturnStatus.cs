namespace GekkoSuite.Api.Enums;

public enum ReturnStatus
{
    // Unused in v1 — every return is created COMPLETED directly (see OrderService.CreateReturnAsync).
    // Kept for the approval-step/void-action work docs/returns.md defers to a later phase.
    PENDING,
    COMPLETED,
    VOIDED,
}
