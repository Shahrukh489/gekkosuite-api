using System.Text.RegularExpressions;

using GekkoSuite.Api.Dtos;
using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Exceptions;
using GekkoSuite.Api.Repositories;

namespace GekkoSuite.Api.Services;

public partial class ShippingAddressService : IShippingAddressService
{
    // A dealer with dozens of addresses is a data problem, not a feature.
    private const int MaxAddressesPerDealer = 50;

    private readonly IShippingAddressRepository _repository;
    private readonly IBusinessCustomerRepository _businessCustomerRepository;

    public ShippingAddressService(IShippingAddressRepository repository, IBusinessCustomerRepository businessCustomerRepository)
    {
        _repository = repository;
        _businessCustomerRepository = businessCustomerRepository;
    }

    [GeneratedRegex("^[0-9]{5}(-[0-9]{4})?$")]
    private static partial Regex UsZipPattern();

    [GeneratedRegex("^[A-Z]{2}$")]
    private static partial Regex TwoLetterPattern();

    /// <inheritdoc />
    public async Task<List<ShippingAddressDto>?> GetAddressesAsync(Guid organizationId, Guid customerId)
    {
        if (await _businessCustomerRepository.GetBusinessCustomerByIdAsync(organizationId, customerId) is null)
        {
            return null;
        }

        return await ListAsync(organizationId, customerId);
    }

    /// <inheritdoc />
    public async Task<List<ShippingAddressDto>?> CreateAddressAsync(Guid organizationId, Guid customerId, SaveShippingAddressRequest request)
    {
        if (await _businessCustomerRepository.GetBusinessCustomerByIdAsync(organizationId, customerId) is null)
        {
            return null;
        }

        ShippingAddressEntity address = Validate(request);
        if ((await _repository.GetAddressesAsync(organizationId, customerId)).Count() >= MaxAddressesPerDealer)
        {
            throw new BadRequestException($"A dealer can have at most {MaxAddressesPerDealer} shipping addresses. Delete one first.");
        }

        address.AddressId = Guid.NewGuid();
        address.CustomerId = customerId;
        await _repository.CreateAddressAsync(organizationId, address);
        return await ListAsync(organizationId, customerId);
    }

    /// <inheritdoc />
    public async Task<List<ShippingAddressDto>?> UpdateAddressAsync(Guid organizationId, Guid customerId, Guid addressId, SaveShippingAddressRequest request)
    {
        ShippingAddressEntity address = Validate(request);
        address.AddressId = addressId;
        address.CustomerId = customerId;
        if (!await _repository.UpdateAddressAsync(organizationId, address))
        {
            return null;
        }

        return await ListAsync(organizationId, customerId);
    }

    /// <inheritdoc />
    public async Task<List<ShippingAddressDto>?> DeleteAddressAsync(Guid organizationId, Guid customerId, Guid addressId)
    {
        if (!await _repository.DeleteAddressAsync(organizationId, customerId, addressId))
        {
            return null;
        }

        return await ListAsync(organizationId, customerId);
    }

    /// <inheritdoc />
    public async Task<ShippingAddressEntity?> ResolveForOrderAsync(Guid organizationId, Guid customerId, Guid? addressId)
    {
        if (addressId is not null)
        {
            return await _repository.GetAddressAsync(organizationId, customerId, addressId.Value) ?? throw new BadRequestException("That shipping address isn't on your account any more. Choose another one.");
        }

        IEnumerable<ShippingAddressEntity> addresses = await _repository.GetAddressesAsync(organizationId, customerId);
        return addresses.FirstOrDefault(address => address.IsDefault) ?? addresses.FirstOrDefault();
    }

    /// <inheritdoc />
    public async Task<bool> SetOrderShipToAsync(Guid organizationId, Guid customerId, Guid orderId, Guid addressId)
    {
        ShippingAddressEntity? address = await _repository.GetAddressAsync(organizationId, customerId, addressId);
        if (address is null)
        {
            return false;
        }

        return await _repository.SetOrderShipToAsync(organizationId, orderId, address);
    }

    /// <inheritdoc />
    public Task<bool> SetOrderShipToAddressAsync(Guid organizationId, Guid customerId, Guid orderId, SaveShippingAddressRequest request)
    {
        ShippingAddressEntity address = Validate(request);
        address.CustomerId = customerId;
        return _repository.SetOrderShipToAsync(organizationId, orderId, address);
    }

    /// <inheritdoc />
    public Task<bool> SetFulfillmentMethodAsync(Guid organizationId, Guid orderId, string? method)
    {
        return _repository.SetFulfillmentMethodAsync(organizationId, orderId, ParseFulfillmentMethod(method));
    }

    /// <inheritdoc />
    public string ParseFulfillmentMethod(string? method)
    {
        string value = string.IsNullOrWhiteSpace(method) ? "SHIP" : method.Trim().ToUpperInvariant();
        if (value is not ("SHIP" or "PICKUP"))
        {
            throw new BadRequestException("Choose shipping or pickup.");
        }

        return value;
    }

    /// <summary>The dealer's addresses as DTOs.</summary>
    /// <param name="organizationId">The org.</param>
    /// <param name="customerId">The dealer.</param>
    /// <returns>The list.</returns>
    private async Task<List<ShippingAddressDto>> ListAsync(Guid organizationId, Guid customerId)
    {
        IEnumerable<ShippingAddressEntity> addresses = await _repository.GetAddressesAsync(organizationId, customerId);
        return addresses.Select(ShippingAddressDto.FromEntity).ToList();
    }

    /// <summary>Checks a street address on its own (no recipient), e.g. a store's return address. Same rules as Validate.</summary>
    /// <param name="line1">Street.</param>
    /// <param name="city">City.</param>
    /// <param name="state">State.</param>
    /// <param name="postalCode">ZIP.</param>
    /// <param name="country">Country code; US when blank.</param>
    /// <param name="phone">Phone.</param>
    /// <returns>The cleaned parts (Line1, City, State, PostalCode, Country, Phone).</returns>
    public static ShippingAddressEntity ValidateAddressParts(string? line1, string? city, string? state, string? postalCode, string? country, string? phone)
    {
        return Validate(new SaveShippingAddressRequest { Company = "-", Line1 = line1, City = city, State = state, PostalCode = postalCode, Country = country, Phone = phone });
    }

    /// <summary>Trims the request, blanks become none, and checks what a carrier needs to print a label.</summary>
    /// <param name="request">The request.</param>
    /// <returns>The cleaned address (no ids set).</returns>
    private static ShippingAddressEntity Validate(SaveShippingAddressRequest request)
    {
        string? recipient = Clean(request.RecipientName, 200, "The recipient name");
        string? company = Clean(request.Company, 200, "The company");
        if (recipient is null && company is null)
        {
            throw new BadRequestException("Enter a recipient name or a company, so the carrier knows who the package is for.");
        }

        string country = (Clean(request.Country, 2, "The country") ?? "US").ToUpperInvariant();
        if (!TwoLetterPattern().IsMatch(country))
        {
            throw new BadRequestException("The country must be a two-letter code, such as US or CA.");
        }

        string state = Required(request.State, 100, "The state");
        string postalCode = Required(request.PostalCode, 20, "The ZIP code");
        if (country == "US")
        {
            state = state.ToUpperInvariant();
            if (!TwoLetterPattern().IsMatch(state))
            {
                throw new BadRequestException("Use the two-letter state code, such as CA or NY.");
            }

            if (!UsZipPattern().IsMatch(postalCode))
            {
                throw new BadRequestException("The ZIP code must be 5 digits (or ZIP+4, like 94107-1234).");
            }
        }

        return new ShippingAddressEntity
        {
            Label = Clean(request.Label, 100, "The label"),
            RecipientName = recipient,
            Company = company,
            Line1 = Required(request.Line1, 200, "The street address"),
            Line2 = Clean(request.Line2, 200, "Address line 2"),
            City = Required(request.City, 100, "The city"),
            State = state,
            PostalCode = postalCode,
            Country = country,
            Phone = Clean(request.Phone, 40, "The phone number"),
            IsDefault = request.IsDefault,
        };
    }

    /// <summary>Trimmed text, null when blank; too long is a client error.</summary>
    /// <param name="value">The input.</param>
    /// <param name="maxLength">Column limit.</param>
    /// <param name="what">The field, for the message.</param>
    /// <returns>The text or null.</returns>
    private static string? Clean(string? value, int maxLength, string what)
    {
        string? trimmed = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (trimmed is not null && trimmed.Length > maxLength)
        {
            throw new BadRequestException($"{what} can be at most {maxLength} characters.");
        }

        return trimmed;
    }

    /// <summary>Like Clean, but blank is a client error.</summary>
    /// <param name="value">The input.</param>
    /// <param name="maxLength">Column limit.</param>
    /// <param name="what">The field, for the message.</param>
    /// <returns>The text.</returns>
    private static string Required(string? value, int maxLength, string what)
    {
        return Clean(value, maxLength, what) ?? throw new BadRequestException($"{what} is required.");
    }
}
