using Dapper;
using Npgsql;

using GekkoSuite.Api.Entities;

namespace GekkoSuite.Api.Repositories;

public class AccountsReceivableRepository : BaseRepository, IAccountsReceivableRepository
{
    // What live payments (not voided) have paid on an invoice.
    private const string PaidOnInvoice = """
        COALESCE((SELECT SUM(a.amount)
                  FROM ar_payment_allocation a
                  JOIN ar_payment p ON p.payment_id = a.payment_id AND p.voided_at IS NULL
                  WHERE a.invoice_id = i.invoice_id), 0)
        """;

    // Dealer orders awaiting approval, with who/where and the dealer's terms. Callers add filters and order.
    private const string PendingOrderSelect = """
        SELECT
            o.order_id AS OrderId,
            o.order_number AS OrderNumber,
            o.customer_id AS CustomerId,
            c.name AS DealerName,
            s.name AS StoreName,
            cc.name AS PlacedByName,
            cc.email AS PlacedByEmail,
            org.name AS OrganizationName,
            o.total AS Total,
            COALESCE((SELECT SUM(op.quantity) FROM sales_order_product op WHERE op.order_id = o.order_id), 0)::int AS ItemCount,
            o.created_at AS CreatedAt,
            o.approval_reason AS ApprovalReason,
            cbd.billing_terms AS BillingTerms
        FROM sales_order o
        JOIN customer c ON c.customer_id = o.customer_id
        LEFT JOIN customer_business_detail cbd ON cbd.customer_id = c.customer_id
        JOIN store s ON s.store_id = o.store_id
        JOIN customer_contact cc ON cc.customer_contact_id = o.placed_by_contact_id
        JOIN organization org ON org.organization_id = o.organization_id
        WHERE o.organization_id = @organizationId
          AND o.approval_status = 'PENDING'
        """;

    public AccountsReceivableRepository(NpgsqlDataSource db) : base(db)
    {
    }

    /// <inheritdoc />
    public Task<IEnumerable<ArInvoiceEntity>> GetInvoicesAsync(Guid organizationId, Guid customerId)
    {
        const string sql = $"""
            SELECT
                i.invoice_id AS InvoiceId,
                i.order_id AS OrderId,
                i.invoice_number AS InvoiceNumber,
                i.invoice_date AS InvoiceDate,
                i.due_date AS DueDate,
                i.total AS Total,
                {PaidOnInvoice} AS Paid,
                (o.status = 'VOIDED') AS IsVoid
            FROM ar_invoice i
            JOIN sales_order o ON o.order_id = i.order_id
            WHERE i.organization_id = @organizationId
              AND i.customer_id = @customerId
            ORDER BY i.invoice_date DESC, i.created_at DESC
            """;

        return QueryAsync<ArInvoiceEntity>(organizationId, sql, new { organizationId, customerId });
    }

    /// <inheritdoc />
    public Task<IEnumerable<ArPaymentEntity>> GetPaymentsAsync(Guid organizationId, Guid customerId)
    {
        const string sql = """
            SELECT
                p.payment_id AS PaymentId,
                p.method AS Method,
                p.amount AS Amount,
                p.received_on AS ReceivedOn,
                p.reference AS Reference,
                p.notes AS Notes,
                NULLIF(trim(concat_ws(' ', u.first_name, u.last_name)), '') AS RecordedByName,
                p.created_at AS CreatedAt,
                p.voided_at AS VoidedAt,
                p.void_reason AS VoidReason,
                COALESCE(
                    (SELECT json_agg(json_build_object('invoiceId', i.invoice_id, 'invoiceNumber', i.invoice_number, 'amount', a.amount) ORDER BY i.invoice_date, i.invoice_number)
                     FROM ar_payment_allocation a
                     JOIN ar_invoice i ON i.invoice_id = a.invoice_id
                     JOIN sales_order o ON o.order_id = i.order_id AND o.status <> 'VOIDED'
                     WHERE a.payment_id = p.payment_id),
                    '[]'
                ) AS Allocations
            FROM ar_payment p
            LEFT JOIN user_account u ON u.user_id = p.recorded_by_user_id
            WHERE p.organization_id = @organizationId
              AND p.customer_id = @customerId
            ORDER BY p.received_on DESC, p.created_at DESC
            """;

        return QueryAsync<ArPaymentEntity>(organizationId, sql, new { organizationId, customerId });
    }

    /// <inheritdoc />
    public Task<ArCustomerTermsEntity?> GetTermsAsync(Guid organizationId, Guid customerId)
    {
        const string sql = """
            SELECT cbd.billing_terms AS BillingTerms, cbd.credit_limit AS CreditLimit, COALESCE(cbd.purchase_order_required, FALSE) AS PurchaseOrderRequired
            FROM customer c
            LEFT JOIN customer_business_detail cbd ON cbd.customer_id = c.customer_id
            WHERE c.customer_id = @customerId
              AND c.organization_id = @organizationId
              AND c.customer_type = 'BUSINESS'
              AND NOT c.is_deleted
            """;

        return QuerySingleOrDefaultAsync<ArCustomerTermsEntity>(organizationId, sql, new { organizationId, customerId });
    }

    /// <inheritdoc />
    public Task RecordPaymentAsync(Guid organizationId, Guid customerId, Guid paymentId, string method, decimal amount, DateOnly receivedOn, string? reference, string? notes, Guid userId)
    {
        const string sql = """
            INSERT INTO ar_payment (payment_id, organization_id, customer_id, method, amount, received_on, reference, notes, recorded_by_user_id)
            VALUES (@paymentId, @organizationId, @customerId, @method, @amount, @receivedOn, @reference, @notes, @userId)
            """;

        return RunInTransactionAsync(organizationId, async connection =>
        {
            await LockAccountAsync(connection, customerId);
            await connection.ExecuteAsync(sql, new { paymentId, organizationId, customerId, method, amount, receivedOn, reference, notes, userId });
            await ApplyCreditOnConnectionAsync(connection, organizationId, customerId);
            return true;
        });
    }

    /// <inheritdoc />
    public Task<bool> VoidPaymentAsync(Guid organizationId, Guid customerId, Guid paymentId, Guid userId, string reason)
    {
        const string sql = """
            UPDATE ar_payment
            SET voided_at = now(), voided_by_user_id = @userId, void_reason = @reason
            WHERE payment_id = @paymentId
              AND customer_id = @customerId
              AND organization_id = @organizationId
              AND voided_at IS NULL
            """;

        return RunInTransactionAsync(organizationId, async connection =>
        {
            await LockAccountAsync(connection, customerId);
            int voided = await connection.ExecuteAsync(sql, new { paymentId, customerId, organizationId, userId, reason });
            if (voided == 0)
            {
                return false;
            }

            // The invoices it paid are open again; other credit on the account may cover them.
            await ApplyCreditOnConnectionAsync(connection, organizationId, customerId);
            return true;
        });
    }

    /// <inheritdoc />
    public Task<OnlinePaymentRecording> RecordOnlinePaymentAsync(Guid organizationId, Guid customerId, Guid onlinePaymentId, string method, decimal amount, DateOnly receivedOn, string paymentIntentId, Guid[] invoiceIds, Guid? orderId)
    {
        const string claimSql = """
            UPDATE online_payment
            SET status = 'SUCCEEDED', method = @method, payment_intent_id = @paymentIntentId, updated_at = now()
            WHERE online_payment_id = @onlinePaymentId
              AND organization_id = @organizationId
              AND customer_id = @customerId
              AND status IN ('CREATED', 'PROCESSING')
            """;
        const string insertSql = """
            INSERT INTO ar_payment (payment_id, organization_id, customer_id, method, amount, received_on, reference, notes, stripe_payment_intent_id)
            VALUES (@paymentId, @organizationId, @customerId, @method, @amount, @receivedOn, @paymentIntentId, 'Paid online through Stripe', @paymentIntentId)
            ON CONFLICT DO NOTHING
            """;
        const string linkSql = """
            UPDATE online_payment SET ar_payment_id = @paymentId WHERE online_payment_id = @onlinePaymentId
            """;
        // A pay-first order completes when it's paid, and only then becomes an invoice: dated and due today, as paid by card.
        const string completeOrderSql = """
            UPDATE sales_order
            SET status = 'COMPLETED', prepayment_status = 'PAID'
            WHERE order_id = @orderId
              AND organization_id = @organizationId
              AND customer_id = @customerId
              AND prepayment_status = 'AWAITING'
            """;
        const string invoiceSql = """
            INSERT INTO ar_invoice (organization_id, customer_id, order_id, invoice_number, invoice_date, due_date, total)
            SELECT o.organization_id, o.customer_id, o.order_id, o.order_number, @receivedOn, @receivedOn, o.total
            FROM sales_order o
            WHERE o.order_id = @orderId
            RETURNING invoice_id
            """;

        return RunInTransactionAsync(organizationId, async connection =>
        {
            await LockAccountAsync(connection, customerId);

            // Only one delivery of the webhook gets past this: the status moves once.
            if (await connection.ExecuteAsync(claimSql, new { onlinePaymentId, organizationId, customerId, method, paymentIntentId }) == 0)
            {
                return OnlinePaymentRecording.AlreadyRecorded;
            }

            bool orderCompleted = false;
            Guid[] targets = invoiceIds;
            if (orderId is not null && await connection.ExecuteAsync(completeOrderSql, new { orderId, organizationId, customerId }) > 0)
            {
                Guid invoiceId = await connection.QuerySingleAsync<Guid>(invoiceSql, new { orderId, receivedOn });
                targets = [invoiceId];
                orderCompleted = true;
            }

            var paymentId = Guid.NewGuid();
            if (await connection.ExecuteAsync(insertSql, new { paymentId, organizationId, customerId, method, amount, receivedOn, paymentIntentId }) == 0)
            {
                return OnlinePaymentRecording.AlreadyRecorded;
            }

            await connection.ExecuteAsync(linkSql, new { paymentId, onlinePaymentId });
            await AllocateToInvoicesOnConnectionAsync(connection, customerId, paymentId, amount, targets);
            await ApplyCreditOnConnectionAsync(connection, organizationId, customerId);
            return orderCompleted ? OnlinePaymentRecording.RecordedAndOrderCompleted : OnlinePaymentRecording.Recorded;
        });
    }

    /// <inheritdoc />
    public Task<bool> ReduceOnlinePaymentAsync(Guid organizationId, Guid customerId, Guid onlinePaymentId, string paymentIntentId, decimal keptAmount, decimal? refundedAmount, string reason)
    {
        const string liveSql = """
            SELECT payment_id AS PaymentId, method AS Method, amount AS Amount, received_on AS ReceivedOn
            FROM ar_payment
            WHERE stripe_payment_intent_id = @paymentIntentId
              AND organization_id = @organizationId
              AND customer_id = @customerId
              AND voided_at IS NULL
            """;
        const string voidSql = """
            UPDATE ar_payment SET voided_at = now(), void_reason = @reason WHERE payment_id = @paymentId
            """;
        const string insertSql = """
            INSERT INTO ar_payment (payment_id, organization_id, customer_id, method, amount, received_on, reference, notes, stripe_payment_intent_id)
            VALUES (@paymentId, @organizationId, @customerId, @Method, @keptAmount, @ReceivedOn, @paymentIntentId, @notes, @paymentIntentId)
            """;
        const string linkSql = """
            UPDATE online_payment
            SET ar_payment_id = @paymentId, refunded_amount = COALESCE(@refundedAmount, refunded_amount), updated_at = now()
            WHERE online_payment_id = @onlinePaymentId
            """;

        return RunInTransactionAsync(organizationId, async connection =>
        {
            await LockAccountAsync(connection, customerId);

            LivePayment? live = await connection.QuerySingleOrDefaultAsync<LivePayment>(liveSql, new { paymentIntentId, organizationId, customerId });
            if (live is null || live.Amount <= keptAmount)
            {
                return false;
            }

            // The ledger never edits an amount: the old payment is voided and what's left is recorded afresh.
            await connection.ExecuteAsync(voidSql, new { paymentId = live.PaymentId, reason });

            Guid? newPaymentId = null;
            if (keptAmount > 0)
            {
                newPaymentId = Guid.NewGuid();
                await connection.ExecuteAsync(insertSql, new { paymentId = newPaymentId, organizationId, customerId, live.Method, keptAmount, live.ReceivedOn, paymentIntentId, notes = $"Paid online through Stripe; {reason}" });
            }

            await connection.ExecuteAsync(linkSql, new { paymentId = newPaymentId, refundedAmount, onlinePaymentId });
            await ApplyCreditOnConnectionAsync(connection, organizationId, customerId);
            return true;
        });
    }

    /// <inheritdoc />
    public Task ApplyCreditAsync(Guid organizationId, Guid customerId)
    {
        return RunInTransactionAsync(organizationId, async connection =>
        {
            await LockAccountAsync(connection, customerId);
            await ApplyCreditOnConnectionAsync(connection, organizationId, customerId);
            return true;
        });
    }

    /// <inheritdoc />
    public Task<decimal> GetPendingApprovalTotalAsync(Guid organizationId, Guid customerId)
    {
        const string sql = """
            SELECT COALESCE(SUM(o.total), 0)
            FROM sales_order o
            WHERE o.organization_id = @organizationId
              AND o.customer_id = @customerId
              AND o.approval_status = 'PENDING'
            """;

        return QuerySingleAsync<decimal>(organizationId, sql, new { organizationId, customerId });
    }

    /// <inheritdoc />
    public Task<IEnumerable<PendingDealerOrderEntity>> GetPendingOrdersAsync(Guid organizationId, Guid? customerId)
    {
        string sql = $"""
            {PendingOrderSelect}
              AND (@customerId::uuid IS NULL OR o.customer_id = @customerId::uuid)
            ORDER BY o.created_at
            """;

        return QueryAsync<PendingDealerOrderEntity>(organizationId, sql, new { organizationId, customerId });
    }

    /// <inheritdoc />
    public Task<PendingDealerOrderEntity?> GetPendingOrderAsync(Guid organizationId, Guid orderId)
    {
        string sql = $"""
            {PendingOrderSelect}
              AND o.order_id = @orderId
            """;

        return QuerySingleOrDefaultAsync<PendingDealerOrderEntity>(organizationId, sql, new { organizationId, orderId });
    }

    /// <inheritdoc />
    public Task<bool> ApproveOrderAsync(Guid organizationId, Guid customerId, Guid orderId, Guid userId, string? note, DateOnly invoiceDate, DateOnly dueDate)
    {
        const string approveSql = """
            UPDATE sales_order
            SET status = 'COMPLETED', approval_status = 'APPROVED', approval_decided_at = now(), approval_decided_by_user_id = @userId, approval_note = @note
            WHERE order_id = @orderId
              AND organization_id = @organizationId
              AND customer_id = @customerId
              AND approval_status = 'PENDING'
            """;

        const string invoiceSql = """
            INSERT INTO ar_invoice (organization_id, customer_id, order_id, invoice_number, invoice_date, due_date, total)
            SELECT o.organization_id, o.customer_id, o.order_id, o.order_number, @invoiceDate, @dueDate, o.total
            FROM sales_order o
            WHERE o.order_id = @orderId
            """;

        return RunInTransactionAsync(organizationId, async connection =>
        {
            await LockAccountAsync(connection, customerId);
            if (await connection.ExecuteAsync(approveSql, new { orderId, organizationId, customerId, userId, note }) == 0)
            {
                return false;
            }

            await connection.ExecuteAsync(invoiceSql, new { orderId, invoiceDate, dueDate });
            await ApplyCreditOnConnectionAsync(connection, organizationId, customerId);
            return true;
        });
    }

    /// <inheritdoc />
    public Task<bool> RejectOrderAsync(Guid organizationId, Guid orderId, Guid userId, string reason)
    {
        const string rejectSql = """
            UPDATE sales_order
            SET status = 'VOIDED', approval_status = 'REJECTED', approval_decided_at = now(), approval_decided_by_user_id = @userId, approval_note = @reason
            WHERE order_id = @orderId
              AND organization_id = @organizationId
              AND approval_status = 'PENDING'
            """;

        // The stock the order held goes back to the shelf (tracked products only, as it was taken).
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
            if (await connection.ExecuteAsync(rejectSql, new { orderId, organizationId, userId, reason }) == 0)
            {
                return false;
            }

            await connection.ExecuteAsync(restockSql, new { orderId });
            return true;
        });
    }

    /// <summary>
    /// Serializes every change to one dealer's account for the rest of the transaction, so two payments
    /// recorded at once can't both apply the same open balance.
    /// </summary>
    /// <param name="connection">The open transaction's connection.</param>
    /// <param name="customerId">The dealer.</param>
    /// <returns>A task.</returns>
    private static Task LockAccountAsync(NpgsqlConnection connection, Guid customerId)
    {
        return connection.ExecuteAsync("SELECT pg_advisory_xact_lock(hashtext('ar:' || @customerId::text))", new { customerId });
    }

    /// <summary>
    /// First-in, first-out: the oldest payment with credit left pays the oldest open invoice (by due date),
    /// until one side runs out. Voided payments and invoices of voided orders take no part.
    /// </summary>
    /// <param name="connection">The open transaction's connection (account already locked).</param>
    /// <param name="organizationId">The org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <returns>A task.</returns>
    private static async Task ApplyCreditOnConnectionAsync(NpgsqlConnection connection, Guid organizationId, Guid customerId)
    {
        const string openInvoicesSql = $"""
            SELECT i.invoice_id AS Id, i.total - {PaidOnInvoice} AS Open
            FROM ar_invoice i
            JOIN sales_order o ON o.order_id = i.order_id AND o.status <> 'VOIDED'
            WHERE i.organization_id = @organizationId
              AND i.customer_id = @customerId
              AND i.total - {PaidOnInvoice} > 0
            ORDER BY i.due_date, i.invoice_date, i.created_at
            """;

        const string creditSql = """
            SELECT p.payment_id AS Id,
                   p.amount - COALESCE((SELECT SUM(a.amount)
                                        FROM ar_payment_allocation a
                                        JOIN ar_invoice i ON i.invoice_id = a.invoice_id
                                        JOIN sales_order o ON o.order_id = i.order_id AND o.status <> 'VOIDED'
                                        WHERE a.payment_id = p.payment_id), 0) AS Open
            FROM ar_payment p
            WHERE p.organization_id = @organizationId
              AND p.customer_id = @customerId
              AND p.voided_at IS NULL
            ORDER BY p.received_on, p.created_at
            """;

        const string allocateSql = """
            INSERT INTO ar_payment_allocation (payment_id, invoice_id, amount)
            VALUES (@paymentId, @invoiceId, @amount)
            ON CONFLICT (payment_id, invoice_id) DO UPDATE SET amount = ar_payment_allocation.amount + EXCLUDED.amount
            """;

        var parameters = new { organizationId, customerId };
        List<OpenAmount> invoices = (await connection.QueryAsync<OpenAmount>(openInvoicesSql, parameters)).ToList();
        List<OpenAmount> credits = (await connection.QueryAsync<OpenAmount>(creditSql, parameters)).Where(credit => credit.Open > 0).ToList();

        int invoiceIndex = 0;
        foreach (OpenAmount credit in credits)
        {
            decimal remaining = credit.Open;
            while (remaining > 0 && invoiceIndex < invoices.Count)
            {
                OpenAmount invoice = invoices[invoiceIndex];
                decimal applied = Math.Min(remaining, invoice.Open);
                await connection.ExecuteAsync(allocateSql, new { paymentId = credit.Id, invoiceId = invoice.Id, amount = applied });

                remaining -= applied;
                invoice.Open -= applied;
                if (invoice.Open == 0)
                {
                    invoiceIndex++;
                }
            }

            if (invoiceIndex >= invoices.Count)
            {
                break;
            }
        }
    }

    /// <summary>
    /// Applies a new payment to the invoices the dealer chose to pay, in the order given, before the usual
    /// oldest-first pass spreads whatever is left.
    /// </summary>
    /// <param name="connection">The open transaction's connection (account already locked).</param>
    /// <param name="customerId">The dealer (an invoice of anyone else is skipped).</param>
    /// <param name="paymentId">The new payment.</param>
    /// <param name="amount">Its amount.</param>
    /// <param name="invoiceIds">The chosen invoices.</param>
    /// <returns>A task.</returns>
    private static async Task AllocateToInvoicesOnConnectionAsync(NpgsqlConnection connection, Guid customerId, Guid paymentId, decimal amount, Guid[] invoiceIds)
    {
        const string openSql = $"""
            SELECT i.invoice_id AS Id, i.total - {PaidOnInvoice} AS Open
            FROM ar_invoice i
            JOIN sales_order o ON o.order_id = i.order_id AND o.status <> 'VOIDED'
            WHERE i.invoice_id = @invoiceId
              AND i.customer_id = @customerId
            """;
        const string allocateSql = """
            INSERT INTO ar_payment_allocation (payment_id, invoice_id, amount)
            VALUES (@paymentId, @invoiceId, @applied)
            """;

        decimal remaining = amount;
        foreach (Guid invoiceId in invoiceIds.Distinct())
        {
            if (remaining <= 0)
            {
                break;
            }

            OpenAmount? invoice = await connection.QuerySingleOrDefaultAsync<OpenAmount>(openSql, new { invoiceId, customerId });
            if (invoice is null || invoice.Open <= 0)
            {
                continue;
            }

            decimal applied = Math.Min(remaining, invoice.Open);
            await connection.ExecuteAsync(allocateSql, new { paymentId, invoiceId, applied });
            remaining -= applied;
        }
    }

    /// <summary>The live ledger payment behind an online payment.</summary>
    private sealed class LivePayment
    {
        /// <summary>The payment.</summary>
        public Guid PaymentId { get; set; }

        /// <summary>CARD or ACH.</summary>
        public string Method { get; set; } = string.Empty;

        /// <summary>Amount.</summary>
        public decimal Amount { get; set; }

        /// <summary>Day received.</summary>
        public DateOnly ReceivedOn { get; set; }
    }

    /// <summary>An invoice still owed, or a payment with credit left.</summary>
    private sealed class OpenAmount
    {
        /// <summary>Invoice or payment id.</summary>
        public Guid Id { get; set; }

        /// <summary>Amount still open.</summary>
        public decimal Open { get; set; }
    }
}
