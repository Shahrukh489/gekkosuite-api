using GekkoSuite.Api.Configurations;
using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Enums;
using GekkoSuite.Api.Exceptions;
using GekkoSuite.Api.Repositories;

namespace GekkoSuite.Api.Services;

/// <summary>
/// Dealer-portal catalog and ordering (docs/dealer-portal.md, "Ordering flow"). A dealer orders from its
/// one home store's live catalog at that store's prices (option A in docs/next-steps.md §1).
/// </summary>
public class DealerService : IDealerService
{
    // Keeps one request from asking the database to price an unbounded cart.
    private const int MaxOrderLines = 200;

    // Match the column limits in 1_0_25.sql.
    private const int MaxPurchaseOrderLength = 50;
    private const int MaxNoteLength = 1000;

    private readonly IDealerAuthRepository _dealerAuthRepository;
    private readonly IDealerRepository _dealerRepository;
    private readonly IOrderRepository _orderRepository;
    private readonly IInvoiceService _invoiceService;
    private readonly IAccountsReceivableRepository _accountsReceivableRepository;
    private readonly IAccountsReceivableService _accountsReceivableService;
    private readonly BusinessCalendar _calendar;
    private readonly InvoiceOptions _invoiceOptions;
    private readonly IOnlinePaymentService _onlinePaymentService;
    private readonly IShipmentService _shipmentService;
    private readonly IShippingAddressService _shippingAddressService;
    private readonly IShippingAddressRepository _shippingAddressRepository;
    private readonly ILogger<DealerService> _logger;

    public DealerService(IDealerAuthRepository dealerAuthRepository, IDealerRepository dealerRepository, IOrderRepository orderRepository, IInvoiceService invoiceService, IAccountsReceivableRepository accountsReceivableRepository, IAccountsReceivableService accountsReceivableService, BusinessCalendar calendar, InvoiceOptions invoiceOptions, IOnlinePaymentService onlinePaymentService, IShipmentService shipmentService, IShippingAddressService shippingAddressService, IShippingAddressRepository shippingAddressRepository, ILogger<DealerService> logger)
    {
        _dealerAuthRepository = dealerAuthRepository;
        _dealerRepository = dealerRepository;
        _orderRepository = orderRepository;
        _invoiceService = invoiceService;
        _accountsReceivableRepository = accountsReceivableRepository;
        _accountsReceivableService = accountsReceivableService;
        _calendar = calendar;
        _invoiceOptions = invoiceOptions;
        _onlinePaymentService = onlinePaymentService;
        _shipmentService = shipmentService;
        _shippingAddressService = shippingAddressService;
        _shippingAddressRepository = shippingAddressRepository;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<List<DealerCatalogItemDto>?> GetCatalogAsync(Guid contactId)
    {
        DealerContactAuthEntity? dealer = await _dealerAuthRepository.GetPortalLoginByIdAsync(contactId);
        if (dealer is null)
        {
            return null;
        }

        if (dealer.HomeStoreId is null)
        {
            return [];
        }

        IEnumerable<DealerCatalogItemEntity> items = await _dealerRepository.GetCatalogAsync(dealer.OrganizationId, dealer.HomeStoreId.Value, dealer.PriceTierId);
        return items.Select(DealerCatalogItemDto.FromEntity).ToList();
    }

    /// <inheritdoc />
    public async Task<List<ShippingAddressDto>?> GetShippingAddressesAsync(Guid contactId)
    {
        DealerContactAuthEntity? dealer = await _dealerAuthRepository.GetPortalLoginByIdAsync(contactId);
        if (dealer is null)
        {
            return null;
        }

        return await _shippingAddressService.GetAddressesAsync(dealer.OrganizationId, dealer.CustomerId) ?? [];
    }

    /// <inheritdoc />
    public async Task<List<ShippingAddressDto>?> CreateShippingAddressAsync(Guid contactId, SaveShippingAddressRequest request)
    {
        DealerContactAuthEntity? dealer = await _dealerAuthRepository.GetPortalLoginByIdAsync(contactId);
        if (dealer is null)
        {
            return null;
        }

        return await _shippingAddressService.CreateAddressAsync(dealer.OrganizationId, dealer.CustomerId, request);
    }

    /// <inheritdoc />
    public async Task<List<ShippingAddressDto>?> UpdateShippingAddressAsync(Guid contactId, Guid addressId, SaveShippingAddressRequest request)
    {
        DealerContactAuthEntity? dealer = await _dealerAuthRepository.GetPortalLoginByIdAsync(contactId);
        if (dealer is null)
        {
            return null;
        }

        return await _shippingAddressService.UpdateAddressAsync(dealer.OrganizationId, dealer.CustomerId, addressId, request);
    }

    /// <inheritdoc />
    public async Task<List<ShippingAddressDto>?> DeleteShippingAddressAsync(Guid contactId, Guid addressId)
    {
        DealerContactAuthEntity? dealer = await _dealerAuthRepository.GetPortalLoginByIdAsync(contactId);
        if (dealer is null)
        {
            return null;
        }

        return await _shippingAddressService.DeleteAddressAsync(dealer.OrganizationId, dealer.CustomerId, addressId);
    }

    /// <inheritdoc />
    public async Task<DealerOrderDto?> CreateOrderAsync(Guid contactId, CreateDealerOrderRequest request)
    {
        DealerContactAuthEntity? dealer = await _dealerAuthRepository.GetPortalLoginByIdAsync(contactId);
        if (dealer is null)
        {
            return null;
        }

        // Only net terms let a dealer order on account; everyone else pays by card now (docs/online-payments.md).
        ArCustomerTermsEntity? terms = await _accountsReceivableRepository.GetTermsAsync(dealer.OrganizationId, dealer.CustomerId);
        string? purchaseOrderNumber = CleanText(request.PurchaseOrderNumber, MaxPurchaseOrderLength, "The PO number");
        string? dealerNote = CleanText(request.Note, MaxNoteLength, "The note");
        if (terms?.PurchaseOrderRequired == true && purchaseOrderNumber is null)
        {
            throw new BadRequestException($"{dealer.OrganizationName} needs your PO number on every order. Enter it before placing the order.");
        }

        // Shipped orders need an address (the one chosen, else the default); a pickup order has none.
        string fulfillmentMethod = _shippingAddressService.ParseFulfillmentMethod(request.FulfillmentMethod);
        ShippingAddressEntity? shipTo = null;
        if (fulfillmentMethod == "SHIP")
        {
            shipTo = await _shippingAddressService.ResolveForOrderAsync(dealer.OrganizationId, dealer.CustomerId, request.ShippingAddressId) ?? throw new BadRequestException("Add a shipping address so we know where to send this order, or choose pickup.");
        }

        bool payFirst = BillingTermsRules.PaysAtCheckout(terms?.BillingTerms);
        PaymentAccountEntity? payFirstAccount = null;
        if (payFirst)
        {
            payFirstAccount = await _onlinePaymentService.GetPayFirstAccountAsync(dealer.OrganizationId) ?? throw new BadRequestException($"Your account with {dealer.OrganizationName} pays by card when ordering, but online payment isn't available right now. Contact {dealer.OrganizationName} to place an order.");
        }

        PricedCart cart = await PriceCartAsync(dealer, request.Lines);
        Guid organizationId = dealer.OrganizationId;
        Guid storeId = cart.StoreId;
        List<CreateOrderLineDto> lines = cart.Lines.Select(line => new CreateOrderLineDto { ProductId = line.Product.StoreProductId, Quantity = line.Quantity, UnitPrice = line.Product.Price }).ToList();
        decimal subtotal = cart.Subtotal;
        decimal taxTotal = cart.TaxTotal;
        decimal total = cart.Total;

        // Billed on account, so the order is also an invoice, due by the dealer's terms — unless it takes the
        // dealer over its credit limit: then it waits for staff approval, holding its stock, and the invoice is
        // made when it's approved (docs/accounts-receivable.md, step 2).
        // A pay-first order is paid before it counts, so the credit limit doesn't apply to it.
        DateTimeOffset now = DateTimeOffset.UtcNow;
        string? approvalReason = payFirst ? null : await _accountsReceivableService.GetApprovalReasonAsync(organizationId, dealer.CustomerId, total);
        bool requiresApproval = approvalReason is not null;
        DateOnly invoiceDate = _calendar.DateOf(now);

        var orderId = Guid.NewGuid();
        // Pay-first: held (OPEN, stock taken) with no invoice until the card payment succeeds.
        bool hasInvoiceNow = !requiresApproval && !payFirst;
        PaymentMethod paymentMethod = payFirst ? PaymentMethod.CARD : PaymentMethod.ACCOUNT;
        var dto = new CreateOrderDto
        {
            InvoiceDate = hasInvoiceNow ? invoiceDate : null,
            InvoiceDueDate = hasInvoiceNow ? invoiceDate.AddDays(BillingTermsRules.DaysToPay(terms?.BillingTerms)) : null,
            RequiresApproval = requiresApproval,
            AwaitingPayment = payFirst,
            PurchaseOrderNumber = purchaseOrderNumber,
            DealerNote = dealerNote,
            ShipTo = shipTo,
            FulfillmentMethod = fulfillmentMethod,
            ApprovalReason = approvalReason,
            OrderId = orderId,
            OrganizationId = organizationId,
            StoreId = storeId,
            SoldByUserId = null,
            CustomerId = null,
            Channel = SalesChannel.DEALER_PORTAL,
            DealerCustomerId = dealer.CustomerId,
            PlacedByContactId = dealer.CustomerContactId,
            PaymentMethod = paymentMethod,
            Subtotal = subtotal,
            DiscountTotal = 0m,
            TaxTotal = taxTotal,
            Total = total,
            Lines = lines,
            Payments = [new CreateOrderPaymentDto { Method = paymentMethod, Amount = total, Tendered = null }],
            RejectOversell = true,
        };

        await _orderRepository.CreateOrderAsync(dto, now);

        // The stock check above ran before the store's checkout lock; the repository repeats it under the lock
        // and writes nothing if another order took the stock in between. No order then means exactly that.
        DealerOrderEntity? created = await _dealerRepository.GetOrderAsync(organizationId, dealer.CustomerId, orderId);
        if (created is null)
        {
            _logger.LogInformation("Dealer order by contact {ContactId} at store {StoreId} not placed: stock ran out while it was being placed.", contactId, storeId);
            throw new BadRequestException("Some of these items just sold out while your order was being placed. Refresh the catalog and try again.");
        }

        _logger.LogInformation("Dealer order {OrderId} placed by contact {ContactId} at store {StoreId}, total {Total}.", orderId, contactId, storeId, total);

        if (payFirst && payFirstAccount is not null)
        {
            DealerOrderDto held = DealerOrderDto.FromEntity(created);
            held.CheckoutUrl = await _onlinePaymentService.StartOrderCheckoutAsync(dealer, payFirstAccount, orderId, created.OrderNumber, total);
            return held;
        }

        if (requiresApproval)
        {
            _logger.LogInformation("Dealer order {OrderId} awaits staff approval: {Reason}", orderId, approvalReason);
            return DealerOrderDto.FromEntity(created);
        }

        // Credit already on the account (an overpayment) pays the new invoice straight away. The order stands
        // either way; credit left unapplied still counts in the balance and is applied on the next payment.
        try
        {
            await _accountsReceivableRepository.ApplyCreditAsync(organizationId, dealer.CustomerId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Couldn't apply account credit to dealer order {OrderId}'s invoice.", orderId);
        }

        // The invoice email is sent off the request: the order is placed whether or not mail is slow or down,
        // and the dealer can always download the invoice from the portal.
        if (_invoiceOptions.EmailDealerInvoices)
        {
            _ = Task.Run(() => _invoiceService.EmailDealerInvoiceAsync(organizationId, dealer.CustomerId, orderId));
        }

        return DealerOrderDto.FromEntity(created);
    }

    /// <inheritdoc />
    public async Task<DealerOrderPreviewDto?> PreviewOrderAsync(Guid contactId, CreateDealerOrderRequest request)
    {
        DealerContactAuthEntity? dealer = await _dealerAuthRepository.GetPortalLoginByIdAsync(contactId);
        if (dealer is null)
        {
            return null;
        }

        PricedCart cart = await PriceCartAsync(dealer, request.Lines);
        ArCustomerTermsEntity? terms = await _accountsReceivableRepository.GetTermsAsync(dealer.OrganizationId, dealer.CustomerId);
        bool payFirst = BillingTermsRules.PaysAtCheckout(terms?.BillingTerms);
        string? approvalReason = payFirst ? null : await _accountsReceivableService.GetApprovalReasonAsync(dealer.OrganizationId, dealer.CustomerId, cart.Total);
        ShipFromEntity? pickupStore = await _shippingAddressRepository.GetStoreAddressAsync(dealer.OrganizationId, cart.StoreId);

        return new DealerOrderPreviewDto
        {
            PickupStoreName = pickupStore?.StoreName,
            PickupAddress = pickupStore is null ? null : PickupAddressFormat.Line(pickupStore.Address, pickupStore.City, pickupStore.State, pickupStore.PostalCode),
            Lines = cart.Lines.Select(line => new DealerOrderPreviewLineDto { StoreProductId = line.Product.StoreProductId, Name = line.Product.Name, Sku = line.Product.Sku, Quantity = line.Quantity, UnitPrice = line.Product.Price, LineTotal = line.Product.Price * line.Quantity }).ToList(),
            Subtotal = cart.Subtotal,
            TaxTotal = cart.TaxTotal,
            Total = cart.Total,
            TaxExempt = cart.TaxExempt,
            PayAtCheckout = payFirst,
            RequiresApproval = approvalReason is not null,
            TermsLabel = BillingTermsRules.Label(terms?.BillingTerms),
            PurchaseOrderRequired = terms?.PurchaseOrderRequired == true,
        };
    }

    /// <inheritdoc />
    public async Task<List<DealerOrderDto>?> GetOrdersAsync(Guid contactId)
    {
        DealerContactAuthEntity? dealer = await _dealerAuthRepository.GetPortalLoginByIdAsync(contactId);
        if (dealer is null)
        {
            return null;
        }

        List<DealerOrderEntity> orders = (await _dealerRepository.GetOrdersAsync(dealer.OrganizationId, dealer.CustomerId)).ToList();

        // An order still awaiting payment may have been paid (or its checkout expired) without Stripe's webhook arriving yet.
        bool changed = false;
        foreach (DealerOrderEntity awaiting in orders.Where(order => order.PrepaymentStatus == "AWAITING"))
        {
            changed |= await _onlinePaymentService.SyncOrderPaymentAsync(dealer.OrganizationId, awaiting.OrderId);
        }

        if (changed)
        {
            orders = (await _dealerRepository.GetOrdersAsync(dealer.OrganizationId, dealer.CustomerId)).ToList();
        }

        return orders.Select(DealerOrderDto.FromEntity).ToList();
    }

    /// <inheritdoc />
    public async Task<DealerOrderDto?> GetOrderAsync(Guid contactId, Guid orderId)
    {
        DealerContactAuthEntity? dealer = await _dealerAuthRepository.GetPortalLoginByIdAsync(contactId);
        if (dealer is null)
        {
            return null;
        }

        DealerOrderEntity? order = await _dealerRepository.GetOrderAsync(dealer.OrganizationId, dealer.CustomerId, orderId);
        if (order?.PrepaymentStatus == "AWAITING" && await _onlinePaymentService.SyncOrderPaymentAsync(dealer.OrganizationId, orderId))
        {
            order = await _dealerRepository.GetOrderAsync(dealer.OrganizationId, dealer.CustomerId, orderId);
        }

        if (order is null)
        {
            return null;
        }

        DealerOrderDto dto = DealerOrderDto.FromEntity(order);
        if (order.ShipmentCount > 0)
        {
            dto.Shipments = await _shipmentService.GetShipmentsForDealerAsync(dealer.OrganizationId, orderId);
        }

        return dto;
    }

    /// <summary>
    /// Checks the cart and prices it from the dealer's home-store catalog, at its tier prices, with tax unless the
    /// dealer is exempt. Prices, tax and totals never come from the client. Shared by placing an order and
    /// previewing one, so the review shows exactly what placing it charges.
    /// </summary>
    /// <param name="dealer">The signed-in dealer.</param>
    /// <param name="requestLines">The cart's lines.</param>
    /// <returns>The priced cart.</returns>
    private async Task<PricedCart> PriceCartAsync(DealerContactAuthEntity dealer, List<CreateDealerOrderLineRequest> requestLines)
    {
        if (dealer.HomeStoreId is null)
        {
            throw new BadRequestException("Your account isn't linked to a store yet, so orders can't be placed. Contact your supplier.");
        }

        if (requestLines.Count == 0)
        {
            throw new BadRequestException("Add at least one product before placing an order.");
        }

        if (requestLines.Count > MaxOrderLines)
        {
            throw new BadRequestException($"An order can have at most {MaxOrderLines} lines.");
        }

        if (requestLines.Any(line => line.Quantity <= 0))
        {
            throw new BadRequestException("Every line must have a quantity of at least 1.");
        }

        // The same product on two lines is one line of the combined quantity, so the stock check below sees it all.
        var quantities = requestLines.GroupBy(line => line.StoreProductId).ToDictionary(group => group.Key, group => group.Sum(line => line.Quantity));
        Guid storeId = dealer.HomeStoreId.Value;

        IEnumerable<DealerCatalogItemEntity> products = await _dealerRepository.GetOrderableProductsAsync(dealer.OrganizationId, storeId, dealer.PriceTierId, quantities.Keys.ToArray());
        var productsById = products.ToDictionary(product => product.StoreProductId);
        bool taxExempt = await _dealerRepository.IsTaxExemptAsync(dealer.OrganizationId, dealer.CustomerId);

        var cart = new PricedCart { StoreId = storeId, TaxExempt = taxExempt };
        decimal taxTotal = 0m;

        foreach ((Guid storeProductId, int quantity) in quantities)
        {
            // Another store's product, a deleted one and a made-up id all read the same: not available.
            if (!productsById.TryGetValue(storeProductId, out DealerCatalogItemEntity? product))
            {
                throw new BadRequestException("One of the products in your order is no longer available. Refresh the catalog and try again.");
            }

            // Unlike a register sale, a dealer can't order past what's on hand: the catalog showed them live stock.
            if (product.TrackInventory && quantity > product.Stock)
            {
                throw new BadRequestException(product.Stock <= 0 ? $"{product.Name} is out of stock." : $"Only {product.Stock} of {product.Name} available.");
            }

            decimal lineSubtotal = product.Price * quantity;
            cart.Subtotal += lineSubtotal;
            if (product.IsTaxable && !taxExempt)
            {
                taxTotal += lineSubtotal * product.TaxRate / 100m;
            }

            cart.Lines.Add(new PricedCartLine { Product = product, Quantity = quantity });
        }

        cart.TaxTotal = Math.Round(taxTotal, 2, MidpointRounding.AwayFromZero);
        cart.Total = cart.Subtotal + cart.TaxTotal;
        return cart;
    }

    /// <summary>Trims optional free text from the dealer; null when blank. Throws when it's too long.</summary>
    /// <param name="value">The input.</param>
    /// <param name="maxLength">Longest allowed.</param>
    /// <param name="label">What it is, for the error.</param>
    /// <returns>The trimmed text or null.</returns>
    private static string? CleanText(string? value, int maxLength, string label)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        string trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new BadRequestException($"{label} can be at most {maxLength} characters.");
        }

        return trimmed;
    }

    /// <summary>A checked, priced cart.</summary>
    private sealed class PricedCart
    {
        /// <summary>The dealer's home store.</summary>
        public Guid StoreId { get; set; }

        /// <summary>The lines.</summary>
        public List<PricedCartLine> Lines { get; } = [];

        /// <summary>Before tax.</summary>
        public decimal Subtotal { get; set; }

        /// <summary>Tax, rounded.</summary>
        public decimal TaxTotal { get; set; }

        /// <summary>Subtotal + tax.</summary>
        public decimal Total { get; set; }

        /// <summary>The dealer is tax exempt.</summary>
        public bool TaxExempt { get; set; }
    }

    /// <summary>One line of a priced cart.</summary>
    private sealed class PricedCartLine
    {
        /// <summary>The product as the catalog has it now.</summary>
        public DealerCatalogItemEntity Product { get; set; } = null!;

        /// <summary>How many.</summary>
        public int Quantity { get; set; }
    }
}
