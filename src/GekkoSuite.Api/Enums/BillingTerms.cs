namespace GekkoSuite.Api.Enums;

// How a business customer is invoiced when it doesn't pay at the till (customer_business_detail.billing_terms,
// CHECK-constrained to these values in 1_0_11.sql).
public enum BillingTerms
{
    DUE_ON_RECEIPT,
    NET_15,
    NET_30,
    NET_60,
}
