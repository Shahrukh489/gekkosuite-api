using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Enums;
using GekkoSuite.Api.Exceptions;
using GekkoSuite.Api.Repositories;

namespace GekkoSuite.Api.Services;

public class OrderService : IOrderService
{
    private readonly IOrderRepository _orderRepository;
    private readonly IProductRepository _productRepository;
    private readonly ICustomerRepository _customerRepository;

    public OrderService(IOrderRepository orderRepository, IProductRepository productRepository, ICustomerRepository customerRepository)
    {
        _orderRepository = orderRepository;
        _productRepository = productRepository;
        _customerRepository = customerRepository;
    }

    /// <inheritdoc />
    public async Task<List<OrderDto>> GetStoreOrdersAsync(Guid organizationId, Guid storeId)
    {
        IEnumerable<OrderEntity> orderEntities = await _orderRepository.GetStoreOrdersAsync(organizationId, storeId);
        return orderEntities.Select(OrderDto.FromEntity).ToList();
    }

    /// <inheritdoc />
    public async Task<OrderDto?> GetStoreOrderByIdAsync(Guid organizationId, Guid storeId, Guid orderId)
    {
        OrderEntity? orderEntity = await _orderRepository.GetStoreOrderByIdAsync(organizationId, storeId, orderId);
        return orderEntity is null ? null : OrderDto.FromEntity(orderEntity);
    }

    /// <inheritdoc />
    public async Task<OrderDto> CreateOrderAsync(Guid organizationId, Guid storeId, Guid soldByUserId, CreateOrderRequest request)
    {
        if (request.Lines.Count == 0)
        {
            throw new BadRequestException("The cart is empty.");
        }

        if (request.Lines.Any(line => line.Quantity <= 0))
        {
            throw new BadRequestException("Every line must have a quantity of at least 1.");
        }

        if (request.CustomerId is not null)
        {
            IEnumerable<CustomerEntity> storeCustomers = await _customerRepository.GetStoreCustomersAsync(organizationId, storeId);
            if (!storeCustomers.Any(customer => customer.CustomerId == request.CustomerId))
            {
                throw new BadRequestException("The selected customer is not at this store.");
            }
        }

        // Price, tax, and totals are never taken from the client — every line is repriced here from
        // the store's own current catalog, so a tampered cart can't check out below the real price.
        IEnumerable<ProductEntity> storeProducts = await _productRepository.GetStoreProductsAsync(organizationId, storeId);
        var productsById = storeProducts.ToDictionary(product => product.ProductId);

        var lines = new List<CreateOrderLineDto>();
        decimal subtotal = 0m;
        decimal taxTotal = 0m;

        foreach (CreateOrderLineRequest lineRequest in request.Lines)
        {
            if (!productsById.TryGetValue(lineRequest.ProductId, out ProductEntity? product) || !product.IsActive)
            {
                throw new BadRequestException($"Product {lineRequest.ProductId} is not sellable at this store.");
            }

            var lineSubtotal = product.Price * lineRequest.Quantity;
            subtotal += lineSubtotal;

            if (product.IsTaxable)
            {
                taxTotal += lineSubtotal * product.TaxRate / 100m;
            }

            lines.Add(new CreateOrderLineDto
            {
                ProductId = product.ProductId,
                Quantity = lineRequest.Quantity,
                UnitPrice = product.Price,
            });
        }

        taxTotal = Math.Round(taxTotal, 2, MidpointRounding.AwayFromZero);
        const decimal discountTotal = 0m;
        var total = subtotal - discountTotal + taxTotal;

        // Never trust the client's split any more than its totals: every payment line is validated
        // here, and the amounts must add up to the server-computed total, not whatever the client sent.
        if (request.Payments.Count == 0 || request.Payments.Count > 2)
        {
            throw new BadRequestException("A sale needs 1 or 2 payment lines.");
        }

        var payments = new List<CreateOrderPaymentDto>();
        var seenPaymentMethods = new HashSet<PaymentMethod>();

        foreach (CreateOrderPaymentRequest paymentRequest in request.Payments)
        {
            // ACCOUNT is dealer-portal only (DealerService); a register takes cash or card.
            if (!Enum.TryParse(paymentRequest.Method, out PaymentMethod method) || method is not (PaymentMethod.CASH or PaymentMethod.CARD))
            {
                throw new BadRequestException($"'{paymentRequest.Method}' is not a valid payment method.");
            }

            if (!seenPaymentMethods.Add(method))
            {
                throw new BadRequestException("A sale can't have two payment lines with the same method.");
            }

            if (paymentRequest.Amount <= 0)
            {
                throw new BadRequestException("Every payment line must have a positive amount.");
            }

            payments.Add(new CreateOrderPaymentDto
            {
                Method = method,
                Amount = paymentRequest.Amount,
                Tendered = paymentRequest.Tendered,
            });
        }

        if (payments.Sum(payment => payment.Amount) != total)
        {
            throw new BadRequestException("The payment amounts don't sum to the order total.");
        }

        // SPLIT is only ever this summary of two lines — a sales_order_payment row itself is always the
        // real method (docs/payments.md).
        PaymentMethod paymentMethod = payments.Count == 1 ? payments[0].Method : PaymentMethod.SPLIT;

        var orderId = Guid.NewGuid();
        var dto = new CreateOrderDto
        {
            OrderId = orderId,
            OrganizationId = organizationId,
            StoreId = storeId,
            SoldByUserId = soldByUserId,
            CustomerId = request.CustomerId,
            PaymentMethod = paymentMethod,
            Subtotal = subtotal,
            DiscountTotal = discountTotal,
            TaxTotal = taxTotal,
            Total = total,
            Lines = lines,
            Payments = payments,
        };

        await _orderRepository.CreateOrderAsync(dto, DateTimeOffset.UtcNow);

        OrderDto? createdOrder = await GetStoreOrderByIdAsync(organizationId, storeId, orderId);
        if (createdOrder is null)
        {
            throw new InvalidOperationException($"Order {orderId} was created but could not be read back.");
        }

        return createdOrder;
    }

    /// <inheritdoc />
    public async Task<DashboardSummaryDto> GetStoreDashboardSummaryAsync(Guid organizationId, Guid storeId, DashboardPeriod period)
    {
        DashboardSummaryEntity summaryEntity = await _orderRepository.GetStoreDashboardSummaryAsync(organizationId, storeId, period);
        return DashboardSummaryDto.FromEntity(summaryEntity);
    }

    /// <inheritdoc />
    public async Task<OrganizationDashboardSummaryDto> GetOrganizationDashboardSummaryAsync(Guid organizationId, DashboardPeriod period)
    {
        OrganizationDashboardSummaryEntity summaryEntity = await _orderRepository.GetOrganizationDashboardSummaryAsync(organizationId, period);
        return OrganizationDashboardSummaryDto.FromEntity(summaryEntity);
    }

    /// <inheritdoc />
    public async Task<List<ReturnDto>> GetStoreReturnsAsync(Guid organizationId, Guid storeId)
    {
        IEnumerable<ReturnEntity> returnEntities = await _orderRepository.GetStoreReturnsAsync(organizationId, storeId);
        return returnEntities.Select(ReturnDto.FromEntity).ToList();
    }

    /// <inheritdoc />
    public async Task<ReturnDto?> CreateReturnAsync(Guid organizationId, Guid storeId, Guid orderId, Guid processedByUserId, CreateReturnRequest request)
    {
        OrderEntity? orderEntity = await _orderRepository.GetStoreOrderByIdAsync(organizationId, storeId, orderId);
        if (orderEntity is null)
        {
            return null;
        }

        if (orderEntity.Status != OrderStatus.COMPLETED)
        {
            throw new BadRequestException("Only a completed sale can be returned against.");
        }

        if (!Enum.TryParse(request.RefundMethod, out RefundMethod refundMethod))
        {
            throw new BadRequestException($"'{request.RefundMethod}' is not a valid refund method.");
        }

        if (refundMethod == RefundMethod.STORE_CREDIT && orderEntity.CustomerId is null)
        {
            throw new BadRequestException("Store credit needs a customer attached to the original sale.");
        }

        if (request.Lines.Count == 0)
        {
            throw new BadRequestException("A return needs at least one line.");
        }

        if (request.Lines.Any(line => line.Quantity <= 0))
        {
            throw new BadRequestException("Every returned line must have a quantity of at least 1.");
        }

        if (request.Lines.Select(line => line.ProductId).Distinct().Count() != request.Lines.Count)
        {
            throw new BadRequestException("A return can't list the same product twice.");
        }

        var orderLinesByProduct = orderEntity.Lines.ToDictionary(line => line.ProductId);

        // How much of each line has already come back across earlier returns against this order — a
        // new return can't take back more than what's actually still out with the customer.
        IEnumerable<ReturnProductEntity> alreadyReturned = await _orderRepository.GetReturnedQuantitiesByOrderIdAsync(organizationId, storeId, orderId);
        var alreadyReturnedByProduct = alreadyReturned.ToDictionary(line => line.ProductId, line => line.Quantity);

        var lines = new List<CreateReturnLineDto>();
        decimal refundSubtotal = 0m;

        foreach (CreateReturnLineRequest lineRequest in request.Lines)
        {
            if (!orderLinesByProduct.TryGetValue(lineRequest.ProductId, out OrderProductEntity? orderLine))
            {
                throw new BadRequestException($"Product {lineRequest.ProductId} was not on this order.");
            }

            var alreadyReturnedQuantity = alreadyReturnedByProduct.GetValueOrDefault(lineRequest.ProductId, 0);
            var maxQuantity = orderLine.Quantity - alreadyReturnedQuantity;

            if (lineRequest.Quantity > maxQuantity)
            {
                throw new BadRequestException($"Only {maxQuantity} unit(s) of '{orderLine.Name}' are left to return.");
            }

            // Never the client's price — the original order line's own snapshot, same "never trust the
            // client's totals" rule CreateOrderAsync applies to a sale.
            var refundAmount = orderLine.UnitPrice * lineRequest.Quantity;
            refundSubtotal += refundAmount;

            lines.Add(new CreateReturnLineDto
            {
                ProductId = lineRequest.ProductId,
                Quantity = lineRequest.Quantity,
                SoldPrice = orderLine.UnitPrice,
                RefundAmount = refundAmount,
                Restock = lineRequest.Restock,
            });
        }

        // Refunds the same proportion of tax the original sale actually charged, rather than assuming
        // today's flat rate — a product's tax rate can change between the sale and the return.
        var effectiveTaxRate = orderEntity.Subtotal > 0 ? orderEntity.TaxTotal / orderEntity.Subtotal : 0m;
        var refundTax = Math.Round(refundSubtotal * effectiveTaxRate, 2, MidpointRounding.AwayFromZero);
        var refundTotal = refundSubtotal + refundTax;

        var returnId = Guid.NewGuid();
        var dto = new CreateReturnDto
        {
            ReturnId = returnId,
            OrganizationId = organizationId,
            StoreId = storeId,
            OrderId = orderId,
            CustomerId = orderEntity.CustomerId,
            ProcessedByUserId = processedByUserId,
            Reason = request.Reason,
            RefundMethod = refundMethod,
            RefundTotal = refundTotal,
            Lines = lines,
        };

        await _orderRepository.CreateReturnAsync(dto, DateTimeOffset.UtcNow);

        ReturnEntity? createdReturn = await _orderRepository.GetReturnByIdAsync(organizationId, storeId, returnId);
        if (createdReturn is null)
        {
            throw new InvalidOperationException($"Return {returnId} was created but could not be read back.");
        }

        return ReturnDto.FromEntity(createdReturn);
    }
}
