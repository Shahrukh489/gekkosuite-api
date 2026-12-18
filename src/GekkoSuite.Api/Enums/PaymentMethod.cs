namespace GekkoSuite.Api.Enums;

public enum PaymentMethod
{
    CASH,
    CARD,
    // Only ever appears on sales_order.payment_method as the summary for a two-tender sale; a
    // sales_order_payment row itself is always CASH or CARD, never SPLIT.
    SPLIT,
    // A dealer-portal order billed to the dealer's account (1_0_14.sql). Never accepted from the POS.
    ACCOUNT,
}
