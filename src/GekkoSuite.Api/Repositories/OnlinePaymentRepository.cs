using Dapper;
using Npgsql;

using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;

public class OnlinePaymentRepository : BaseRepository, IOnlinePaymentRepository
{
    private const string AccountSelect = """
        SELECT
            a.organization_id AS OrganizationId,
            a.stripe_account_id AS StripeAccountId,
            a.business_name AS BusinessName,
            a.livemode AS Livemode,
            a.charges_enabled AS ChargesEnabled,
            a.payouts_enabled AS PayoutsEnabled,
            a.details_submitted AS DetailsSubmitted,
            a.allow_card AS AllowCard,
            a.allow_ach AS AllowAch,
            a.connected_at AS ConnectedAt,
            NULLIF(trim(concat_ws(' ', u.first_name, u.last_name)), '') AS ConnectedByName
        FROM organization_payment_account a
        LEFT JOIN user_account u ON u.user_id = a.connected_by_user_id
        """;

    private const string PaymentSelect = """
        SELECT
            online_payment_id AS OnlinePaymentId,
            organization_id AS OrganizationId,
            customer_id AS CustomerId,
            placed_by_contact_id AS PlacedByContactId,
            stripe_account_id AS StripeAccountId,
            checkout_session_id AS CheckoutSessionId,
            payment_intent_id AS PaymentIntentId,
            amount AS Amount,
            invoice_ids AS InvoiceIds,
            order_id AS OrderId,
            checkout_url AS CheckoutUrl,
            status AS Status,
            method AS Method,
            ar_payment_id AS ArPaymentId,
            refunded_amount AS RefundedAmount,
            dispute_status AS DisputeStatus,
            failure_reason AS FailureReason,
            created_at AS CreatedAt
        FROM online_payment
        """;

    public OnlinePaymentRepository(NpgsqlDataSource db) : base(db)
    {
    }

    /// <inheritdoc />
    public Task<PaymentAccountEntity?> GetAccountAsync(Guid organizationId)
    {
        const string sql = $"""
            {AccountSelect}
            WHERE a.organization_id = @organizationId
            """;
        return QuerySingleOrDefaultAsync<PaymentAccountEntity>(organizationId, sql, new { organizationId });
    }

    /// <inheritdoc />
    public Task<Guid?> FindOrganizationByStripeAccountAsync(string stripeAccountId)
    {
        const string sql = "SELECT organization_id FROM organization_payment_account WHERE stripe_account_id = @stripeAccountId";
        return QuerySingleOrDefaultUnscopedAsync<Guid?>(sql, new { stripeAccountId });
    }

    /// <inheritdoc />
    public Task SaveAccountAsync(Guid organizationId, PaymentAccountEntity account, Guid userId)
    {
        const string sql = """
            INSERT INTO organization_payment_account (organization_id, stripe_account_id, business_name, livemode, charges_enabled, payouts_enabled, details_submitted, connected_by_user_id)
            VALUES (@organizationId, @StripeAccountId, @BusinessName, @Livemode, @ChargesEnabled, @PayoutsEnabled, @DetailsSubmitted, @userId)
            ON CONFLICT (organization_id) DO UPDATE SET
                stripe_account_id = EXCLUDED.stripe_account_id,
                business_name = EXCLUDED.business_name,
                livemode = EXCLUDED.livemode,
                charges_enabled = EXCLUDED.charges_enabled,
                payouts_enabled = EXCLUDED.payouts_enabled,
                details_submitted = EXCLUDED.details_submitted,
                allow_card = TRUE,
                allow_ach = TRUE,
                connected_at = now(),
                connected_by_user_id = EXCLUDED.connected_by_user_id,
                updated_at = now()
            """;
        return ExecuteAsync(organizationId, sql, new { organizationId, account.StripeAccountId, account.BusinessName, account.Livemode, account.ChargesEnabled, account.PayoutsEnabled, account.DetailsSubmitted, userId });
    }

    /// <inheritdoc />
    public Task UpdateAccountStatusAsync(Guid organizationId, string stripeAccountId, string? businessName, bool chargesEnabled, bool payoutsEnabled, bool detailsSubmitted)
    {
        const string sql = """
            UPDATE organization_payment_account
            SET business_name = COALESCE(@businessName, business_name),
                charges_enabled = @chargesEnabled,
                payouts_enabled = @payoutsEnabled,
                details_submitted = @detailsSubmitted,
                updated_at = now()
            WHERE organization_id = @organizationId
              AND stripe_account_id = @stripeAccountId
            """;
        return ExecuteAsync(organizationId, sql, new { organizationId, stripeAccountId, businessName, chargesEnabled, payoutsEnabled, detailsSubmitted });
    }

    /// <inheritdoc />
    public async Task<bool> UpdateMethodsAsync(Guid organizationId, bool allowCard, bool allowAch)
    {
        const string sql = """
            UPDATE organization_payment_account
            SET allow_card = @allowCard, allow_ach = @allowAch, updated_at = now()
            WHERE organization_id = @organizationId
            """;
        return await ExecuteAsync(organizationId, sql, new { organizationId, allowCard, allowAch }) > 0;
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAccountAsync(Guid organizationId, string stripeAccountId)
    {
        const string sql = """
            DELETE FROM organization_payment_account
            WHERE organization_id = @organizationId
              AND stripe_account_id = @stripeAccountId
            """;
        return await ExecuteAsync(organizationId, sql, new { organizationId, stripeAccountId }) > 0;
    }

    /// <inheritdoc />
    public Task<IEnumerable<PayableInvoiceEntity>> GetPayableInvoicesAsync(Guid organizationId, Guid customerId)
    {
        const string sql = """
            SELECT i.invoice_id AS InvoiceId, i.invoice_number AS InvoiceNumber, i.total - paid.amount AS Open
            FROM ar_invoice i
            -- Online payment is for dealer-portal orders only; register (POS) sales never reach Stripe.
            JOIN sales_order o ON o.order_id = i.order_id AND o.status <> 'VOIDED' AND o.channel = 'DEALER_PORTAL'
            CROSS JOIN LATERAL (
                SELECT COALESCE(SUM(a.amount), 0) AS amount
                FROM ar_payment_allocation a
                JOIN ar_payment p ON p.payment_id = a.payment_id AND p.voided_at IS NULL
                WHERE a.invoice_id = i.invoice_id
            ) paid
            WHERE i.organization_id = @organizationId
              AND i.customer_id = @customerId
              AND i.total - paid.amount > 0
            ORDER BY i.due_date, i.invoice_date, i.created_at
            """;
        return QueryAsync<PayableInvoiceEntity>(organizationId, sql, new { organizationId, customerId });
    }

    /// <inheritdoc />
    public Task<IEnumerable<Guid>> GetProcessingInvoiceIdsAsync(Guid organizationId, Guid customerId)
    {
        const string sql = """
            SELECT DISTINCT unnest(invoice_ids)
            FROM online_payment
            WHERE organization_id = @organizationId
              AND customer_id = @customerId
              AND status = 'PROCESSING'
            """;
        return QueryAsync<Guid>(organizationId, sql, new { organizationId, customerId });
    }

    /// <inheritdoc />
    public Task CreateAsync(Guid organizationId, OnlinePaymentEntity payment)
    {
        const string sql = """
            INSERT INTO online_payment (online_payment_id, organization_id, customer_id, placed_by_contact_id, stripe_account_id, amount, invoice_ids, order_id)
            VALUES (@OnlinePaymentId, @organizationId, @CustomerId, @PlacedByContactId, @StripeAccountId, @Amount, @InvoiceIds, @OrderId)
            """;
        return ExecuteAsync(organizationId, sql, new { organizationId, payment.OnlinePaymentId, payment.CustomerId, payment.PlacedByContactId, payment.StripeAccountId, payment.Amount, payment.InvoiceIds, payment.OrderId });
    }

    /// <inheritdoc />
    public Task SetCheckoutSessionAsync(Guid organizationId, Guid onlinePaymentId, string checkoutSessionId, string checkoutUrl)
    {
        const string sql = """
            UPDATE online_payment
            SET checkout_session_id = @checkoutSessionId, checkout_url = @checkoutUrl, updated_at = now()
            WHERE online_payment_id = @onlinePaymentId
              AND organization_id = @organizationId
            """;
        return ExecuteAsync(organizationId, sql, new { organizationId, onlinePaymentId, checkoutSessionId, checkoutUrl });
    }

    /// <inheritdoc />
    public Task<OnlinePaymentEntity?> GetAsync(Guid organizationId, Guid onlinePaymentId)
    {
        const string sql = $"""
            {PaymentSelect}
            WHERE online_payment_id = @onlinePaymentId
              AND organization_id = @organizationId
            """;
        return QuerySingleOrDefaultAsync<OnlinePaymentEntity>(organizationId, sql, new { organizationId, onlinePaymentId });
    }

    /// <inheritdoc />
    public Task<OnlinePaymentEntity?> GetByOrderAsync(Guid organizationId, Guid orderId)
    {
        const string sql = $"""
            {PaymentSelect}
            WHERE order_id = @orderId
              AND organization_id = @organizationId
            """;
        return QuerySingleOrDefaultAsync<OnlinePaymentEntity>(organizationId, sql, new { organizationId, orderId });
    }

    /// <inheritdoc />
    public Task<bool> CancelAwaitingOrderAsync(Guid organizationId, Guid orderId)
    {
        const string cancelSql = """
            UPDATE sales_order
            SET status = 'VOIDED', prepayment_status = 'CANCELLED'
            WHERE order_id = @orderId
              AND organization_id = @organizationId
              AND prepayment_status = 'AWAITING'
            """;
        // The stock the order held goes back on the shelf (tracked products only, as it was taken).
        const string restockSql = """
            UPDATE store_product sp
            SET stock = sp.stock + op.quantity, updated_at = now()
            FROM sales_order_product op
            WHERE op.order_id = @orderId
              AND sp.store_product_id = op.store_product_id
              AND sp.track_inventory
            """;

        return RunInTransactionAsync(organizationId, async connection =>
        {
            if (await connection.ExecuteAsync(cancelSql, new { orderId, organizationId }) == 0)
            {
                return false;
            }

            await connection.ExecuteAsync(restockSql, new { orderId });
            return true;
        });
    }

    /// <inheritdoc />
    public Task<OnlinePaymentEntity?> GetByPaymentIntentAsync(Guid organizationId, string paymentIntentId)
    {
        const string sql = $"""
            {PaymentSelect}
            WHERE payment_intent_id = @paymentIntentId
              AND organization_id = @organizationId
            """;
        return QuerySingleOrDefaultAsync<OnlinePaymentEntity>(organizationId, sql, new { organizationId, paymentIntentId });
    }

    /// <inheritdoc />
    public async Task<bool> SetStatusAsync(Guid organizationId, Guid onlinePaymentId, string[] fromStatuses, string toStatus, string? method, string? paymentIntentId, string? failureReason)
    {
        const string sql = """
            UPDATE online_payment
            SET status = @toStatus,
                method = COALESCE(@method, method),
                payment_intent_id = COALESCE(@paymentIntentId, payment_intent_id),
                failure_reason = COALESCE(@failureReason, failure_reason),
                updated_at = now()
            WHERE online_payment_id = @onlinePaymentId
              AND organization_id = @organizationId
              AND status = ANY(@fromStatuses)
            """;
        return await ExecuteAsync(organizationId, sql, new { organizationId, onlinePaymentId, fromStatuses, toStatus, method, paymentIntentId, failureReason }) > 0;
    }

    /// <inheritdoc />
    public Task SetDisputeStatusAsync(Guid organizationId, Guid onlinePaymentId, string disputeStatus)
    {
        const string sql = """
            UPDATE online_payment
            SET dispute_status = @disputeStatus, updated_at = now()
            WHERE online_payment_id = @onlinePaymentId
              AND organization_id = @organizationId
            """;
        return ExecuteAsync(organizationId, sql, new { organizationId, onlinePaymentId, disputeStatus });
    }

    /// <inheritdoc />
    public Task<bool> IsEventHandledAsync(Guid organizationId, string eventId)
    {
        const string sql = "SELECT EXISTS (SELECT 1 FROM stripe_event WHERE event_id = @eventId)";
        return QuerySingleAsync<bool>(organizationId, sql, new { eventId });
    }

    /// <inheritdoc />
    public Task MarkEventHandledAsync(Guid organizationId, string eventId, string eventType)
    {
        const string sql = "INSERT INTO stripe_event (event_id, event_type) VALUES (@eventId, @eventType) ON CONFLICT (event_id) DO NOTHING";
        return ExecuteAsync(organizationId, sql, new { eventId, eventType });
    }
}
