namespace GekkoSuite.Api.Enums;

public enum RefundMethod
{
    CASH,
    CARD,
    // Doesn't hand back money — credits store_customer.store_credit_balance instead.
    STORE_CREDIT,
}
