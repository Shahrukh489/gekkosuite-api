using System.Text;

using Dapper;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.IdentityModel.Tokens;
using System.Threading.RateLimiting;

using GekkoSuite.Api.Auth;
using GekkoSuite.Api.Configurations;
using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Policies;
using GekkoSuite.Api.Repositories;
using GekkoSuite.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// single-line console logs with a short timestamp (default logger)
builder.Logging.AddSimpleConsole(options =>
{
    options.SingleLine = true;
    options.TimestampFormat = "HH:mm:ss ";
});

// map json_agg columns onto entity collections (e.g. a role's permissions)
SqlMapper.AddTypeHandler(new JsonTypeHandler<List<PermissionEntity>>());
SqlMapper.AddTypeHandler(new JsonTypeHandler<List<MembershipEntity>>());
SqlMapper.AddTypeHandler(new JsonTypeHandler<List<SubscriptionEntity>>());
SqlMapper.AddTypeHandler(new JsonTypeHandler<List<OrderProductEntity>>());
SqlMapper.AddTypeHandler(new JsonTypeHandler<List<RecentSaleEntity>>());
SqlMapper.AddTypeHandler(new JsonTypeHandler<List<OrgRecentSaleEntity>>());
SqlMapper.AddTypeHandler(new JsonTypeHandler<List<DashboardChartPointEntity>>());
SqlMapper.AddTypeHandler(new JsonTypeHandler<List<InventoryCheckProductEntity>>());
SqlMapper.AddTypeHandler(new JsonTypeHandler<List<PurchaseOrderProductEntity>>());
SqlMapper.AddTypeHandler(new JsonTypeHandler<List<RegisterSessionReceiptEntity>>());
SqlMapper.AddTypeHandler(new JsonTypeHandler<List<ShipmentPhotoInfoEntity>>());
SqlMapper.AddTypeHandler(new JsonTypeHandler<List<SalesOrderPaymentEntity>>());
SqlMapper.AddTypeHandler(new JsonTypeHandler<List<ReturnProductEntity>>());
SqlMapper.AddTypeHandler(new JsonTypeHandler<Dictionary<string, int>>());
SqlMapper.AddTypeHandler(new JsonTypeHandler<List<ArAllocationEntity>>());
SqlMapper.AddTypeHandler(new DateOnlyTypeHandler());

builder.Services.AddOpenApi();

// CORS is opt-in via config: Cors:AllowedOrigins (a JSON array). Absent/empty — e.g. production — means
// no policy is registered and no cross-origin requests are allowed.
const string CorsPolicyName = "ConfiguredOrigins";
string[] allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
if (allowedOrigins.Length > 0)
{
    builder.Services.AddCors(options =>
    {
        options.AddPolicy(CorsPolicyName, policy =>
        {
            policy.WithOrigins(allowedOrigins)
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials();
        });
    });
}

// serialize enums as their names (e.g. "ORGANIZATION"), not their underlying integer
builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
});

// Suppress the framework's automatic RFC-9110 ProblemDetails body on error responses (e.g. 401);
// endpoints return their own responses, so a bare status code goes out with an empty body.
builder.Services.Configure<Microsoft.AspNetCore.Mvc.ApiBehaviorOptions>(options =>
{
    options.SuppressMapClientErrors = true;
});


// DB Connection
var connectionString =
    Environment.GetEnvironmentVariable("POSTGRES_CONNECTION_STRING")
    ?? builder.Configuration.GetConnectionString("Postgres")
    ?? throw new InvalidOperationException(
        "No Postgres connection string. Set POSTGRES_CONNECTION_STRING or ConnectionStrings:Postgres.");

builder.Services.AddNpgsqlDataSource(connectionString);

// Register App Services
builder.Services.AddSingleton<IOrganizationRepository, OrganizationRepository>();
builder.Services.AddSingleton<IUserRepository, UserRepository>();
builder.Services.AddSingleton<IStoreRepository, StoreRepository>();
builder.Services.AddSingleton<IProductRepository, ProductRepository>();
builder.Services.AddSingleton<ICustomerRepository, CustomerRepository>();
builder.Services.AddSingleton<IRoleRepository, RoleRepository>();
builder.Services.AddSingleton<IOfferingRepository, OfferingRepository>();
builder.Services.AddSingleton<IOrderRepository, OrderRepository>();
builder.Services.AddSingleton<IInventoryCheckRepository, InventoryCheckRepository>();
builder.Services.AddSingleton<ISupplierRepository, SupplierRepository>();
builder.Services.AddSingleton<IPurchaseOrderRepository, PurchaseOrderRepository>();
builder.Services.AddSingleton<IRegisterRepository, RegisterRepository>();
builder.Services.AddSingleton<IBusinessCustomerRepository, BusinessCustomerRepository>();
builder.Services.AddSingleton<IDealerAuthRepository, DealerAuthRepository>();
builder.Services.AddSingleton<IDealerRepository, DealerRepository>();
builder.Services.AddSingleton<IPriceTierRepository, PriceTierRepository>();
builder.Services.AddSingleton<IAccountSetupRepository, AccountSetupRepository>();
builder.Services.AddSingleton<IBrandingRepository, BrandingRepository>();
builder.Services.AddSingleton<IAccountsReceivableRepository, AccountsReceivableRepository>();
builder.Services.AddSingleton<IOrganizationService, OrganizationService>();
builder.Services.AddSingleton<IAuthService, AuthService>();
builder.Services.AddSingleton<IUserService, UserService>();
builder.Services.AddSingleton<IStoreService, StoreService>();
builder.Services.AddSingleton<IProductService, ProductService>();
builder.Services.AddSingleton<ICustomerService, CustomerService>();
builder.Services.AddSingleton<IRoleService, RoleService>();
builder.Services.AddSingleton<IOfferingService, OfferingService>();
builder.Services.AddSingleton<IOrderService, OrderService>();
builder.Services.AddSingleton<IInventoryCheckService, InventoryCheckService>();
builder.Services.AddSingleton<ISupplierService, SupplierService>();
builder.Services.AddSingleton<IPurchaseOrderService, PurchaseOrderService>();
builder.Services.AddSingleton<IRegisterService, RegisterService>();
builder.Services.AddSingleton<IBusinessCustomerService, BusinessCustomerService>();
builder.Services.AddSingleton<IDealerAuthService, DealerAuthService>();
builder.Services.AddSingleton<IDealerService, DealerService>();
builder.Services.AddSingleton<IPriceTierService, PriceTierService>();
builder.Services.AddSingleton<IAccountSetupService, AccountSetupService>();
builder.Services.AddSingleton<IBrandingService, BrandingService>();
builder.Services.AddSingleton<IInvoiceService, InvoiceService>();
builder.Services.AddSingleton<IAccountsReceivableService, AccountsReceivableService>();
builder.Services.AddSingleton<IDealerApprovalService, DealerApprovalService>();
builder.Services.AddSingleton<IOnlinePaymentRepository, OnlinePaymentRepository>();
builder.Services.AddSingleton<IOnlinePaymentService, OnlinePaymentService>();
builder.Services.AddSingleton<IStripeGateway, StripeGateway>();
builder.Services.AddSingleton<IShipmentRepository, ShipmentRepository>();
builder.Services.AddSingleton<IShipmentService, ShipmentService>();
builder.Services.AddSingleton<IShippingAddressRepository, ShippingAddressRepository>();
builder.Services.AddSingleton<IShippingAddressService, ShippingAddressService>();
builder.Services.AddSingleton<IShippingAccountRepository, ShippingAccountRepository>();
builder.Services.AddSingleton<IShippingLabelService, ShippingLabelService>();
builder.Services.AddSingleton<IEasyPostGateway, EasyPostGateway>();
builder.Services.AddSingleton<IPlatformRepository, PlatformRepository>();
builder.Services.AddSingleton<IPlatformAuthService, PlatformAuthService>();
builder.Services.AddSingleton<IPlatformService, PlatformService>();
builder.Services.AddHttpClient(EasyPostGateway.HttpClientName, client =>
{
    client.BaseAddress = new Uri("https://api.easypost.com/v2/");
    client.Timeout = TimeSpan.FromSeconds(30);
});

// Encrypts secrets kept for clients, such as their EasyPost API keys (docs/easypost.md). 32 random bytes, base64,
// from the SECRETS_ENCRYPTION_KEY env var; shipping labels stay off until it's set. Losing it means every client
// has to paste their key again, so keep it with the other production secrets.
builder.Services.AddSingleton(provider => new SecretProtector(Environment.GetEnvironmentVariable("SECRETS_ENCRYPTION_KEY") ?? builder.Configuration["Secrets:EncryptionKey"], provider.GetRequiredService<ILogger<SecretProtector>>()));
builder.Services.AddSingleton<BusinessCalendar>();
builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
builder.Services.AddSingleton<IEmailBranding, EmailBranding>();

// Outgoing email (set-password invites). See EmailOptions for the modes; Development writes .eml files to a
// local folder instead of sending.
var emailOptions = builder.Configuration.GetSection("Email").Get<EmailOptions>() ?? new EmailOptions();
builder.Services.AddSingleton(emailOptions);

// Emails show the GekkoSuite icon from the staff app's public address.
EmailLayout.Configure(emailOptions.StaffAppUrl);

// Online payments through Stripe Connect (docs/online-payments.md). The platform's own keys: the secret key and
// webhook secret come from env vars in production; off (dealers see no Pay button) until all are set.
var stripeOptions = builder.Configuration.GetSection("Stripe").Get<StripeOptions>() ?? new StripeOptions();
stripeOptions.SecretKey = Environment.GetEnvironmentVariable("STRIPE_SECRET_KEY") ?? stripeOptions.SecretKey;
stripeOptions.WebhookSecret = Environment.GetEnvironmentVariable("STRIPE_WEBHOOK_SECRET") ?? stripeOptions.WebhookSecret;
if (string.IsNullOrWhiteSpace(stripeOptions.ConnectRedirectUrl) && !string.IsNullOrWhiteSpace(emailOptions.StaffAppUrl))
{
    stripeOptions.ConnectRedirectUrl = $"{emailOptions.StaffAppUrl.TrimEnd('/')}/organization/payments";
}
builder.Services.AddSingleton(stripeOptions);

// Invoice PDFs (docs/invoices.md): which time zone dates print in, and whether dealer invoices are emailed.
var invoiceOptions = builder.Configuration.GetSection("Invoices").Get<InvoiceOptions>() ?? new InvoiceOptions();
builder.Services.AddSingleton(invoiceOptions);

// Enriches the authenticated principal with the caller's organizationId (resolved from the token's userId).
builder.Services.AddSingleton<IClaimsTransformation, OrganizationClaimsTransformation>();

// Authorization: the provider turns a HasPermission policy name into a requirement, the handler evaluates it.
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddSingleton<IAuthorizationHandler, PermissionHandler>();
builder.Services.AddSingleton<IAuthorizationHandler, FeatureHandler>();

// JWT signing settings
var jwtOptions = new JwtOptions
{
    Secret =
        Environment.GetEnvironmentVariable("JWT_SECRET")
        ?? builder.Configuration["Jwt:Secret"]
        ?? throw new InvalidOperationException("No JWT secret. Set JWT_SECRET or Jwt:Secret."),
    Issuer =
        Environment.GetEnvironmentVariable("JWT_ISSUER")
        ?? builder.Configuration["Jwt:Issuer"]
        ?? "gekkosuite-api",
    Audience =
        Environment.GetEnvironmentVariable("JWT_AUDIENCE")
        ?? builder.Configuration["Jwt:Audience"]
        ?? "gekkosuite-clients",
    AccessTokenLifetimeMinutes = 60
};

// Fail fast if the signing secret is too weak. HS256 needs a key at least as long as its output (256 bits = 32 bytes);
if (Encoding.UTF8.GetByteCount(jwtOptions.Secret) < 32)
{
    throw new InvalidOperationException("JWT secret must be at least 32 bytes for HS256.");
}

builder.Services.AddSingleton(jwtOptions);

// Dealer-portal token settings: its own key (derived from the staff secret unless DEALER_JWT_SECRET is
// set), issuer and audience.
var dealerJwtOptions = DealerJwtOptions.Create(jwtOptions.Secret, Environment.GetEnvironmentVariable("DEALER_JWT_SECRET"));
builder.Services.AddSingleton(dealerJwtOptions);

// Platform-console token settings (docs/platform-console.md): its own key (derived from the staff secret unless
// PLATFORM_JWT_SECRET is set), issuer and audience.
var platformJwtOptions = PlatformJwtOptions.Create(jwtOptions.Secret, Environment.GetEnvironmentVariable("PLATFORM_JWT_SECRET"));
builder.Services.AddSingleton(platformJwtOptions);

// Validate the bearer JWT on every request: pinned HS256, verified signature, and matching issuer, audience, and expiry.
// Anything else is rejected with 401.
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.IncludeErrorDetails = false;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            // check the token's signature (reject tampered/forged tokens)
            ValidateIssuerSigningKey = true,
            // the key the signature is verified against
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Secret)),
            // only accept HS256 — rejects 'none' and RS/HS-confusion tokens
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            // require the token's 'iss' claim to match
            ValidateIssuer = true,
            // the issuer value the token must carry
            ValidIssuer = jwtOptions.Issuer,
            // require the token's 'aud' claim to match
            ValidateAudience = true,
            // the audience value the token must carry
            ValidAudience = jwtOptions.Audience,
            // reject expired tokens (checks the 'exp' claim)
            ValidateLifetime = true,
            // allowed clock drift for exp/nbf — tightened from the 5-minute default
            ClockSkew = TimeSpan.FromSeconds(30)
        };

        // after the standard checks pass, require our custom claims to be present and well-formed
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = context =>
            {
                // the token carries only userId (the org is resolved later by the claims transformation);
                // reject if it is missing or not a valid GUID
                var userId = context.Principal?.FindFirst("userId")?.Value;

                if (!Guid.TryParse(userId, out _))
                {
                    context.Fail("Missing or invalid userId claim.");
                }

                return Task.CompletedTask;
            }
        };
    })
    // Dealer-portal tokens (docs/dealer-portal.md). Only endpoints marked [DealerAuthenticated] use this
    // scheme. Its key, issuer and audience all differ from the staff scheme above, so neither kind of
    // token validates on the other's endpoints.
    .AddJwtBearer(DealerAuth.Scheme, options =>
    {
        options.IncludeErrorDetails = false;
        options.MapInboundClaims = false;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(dealerJwtOptions.SigningKey),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateIssuer = true,
            ValidIssuer = dealerJwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = dealerJwtOptions.Audience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30)
        };

        options.Events = new JwtBearerEvents
        {
            // The signature only proves we issued the token. Whether the dealer may still act is decided
            // live here, every request: revoked access, a reset password, or a deactivated contact or
            // dealer ends the session immediately.
            OnTokenValidated = async context =>
            {
                var dealerAuthService = context.HttpContext.RequestServices.GetRequiredService<IDealerAuthService>();
                IReadOnlyList<System.Security.Claims.Claim>? liveClaims = context.Principal is null ? null : await dealerAuthService.ResolveLiveClaimsAsync(context.Principal);

                if (liveClaims is null || context.Principal?.Identity is not System.Security.Claims.ClaimsIdentity identity)
                {
                    context.Fail("Dealer login is no longer active.");
                    return;
                }

                identity.AddClaims(liveClaims);
            }
        };
    })
    // Platform-console tokens (docs/platform-console.md). Only endpoints marked [PlatformAuthenticated] use this
    // scheme; its key, issuer and audience differ from both schemes above.
    .AddJwtBearer(PlatformAuth.Scheme, options =>
    {
        options.IncludeErrorDetails = false;
        options.MapInboundClaims = false;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(platformJwtOptions.SigningKey),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateIssuer = true,
            ValidIssuer = platformJwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = platformJwtOptions.Audience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30)
        };

        options.Events = new JwtBearerEvents
        {
            // Decided live every request: a deactivated admin or a new password ends the session immediately.
            OnTokenValidated = async context =>
            {
                var platformAuthService = context.HttpContext.RequestServices.GetRequiredService<IPlatformAuthService>();
                if (context.Principal?.Identity is not System.Security.Claims.ClaimsIdentity identity || !await platformAuthService.IsLiveAsync(context.Principal))
                {
                    context.Fail("Platform login is no longer active.");
                    return;
                }

                identity.AddClaim(new System.Security.Claims.Claim(PlatformAuth.LiveClaim, "true"));
            }
        };
    });

// Deny by default: an endpoint with no explicit policy will use this FallBack policy
// which requires an authenticated user
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();

    // [DealerAuthenticated]: a dealer token whose contact resolved live (the customer claim is only ever
    // added by the dealer scheme's OnTokenValidated, never read from the token).
    options.AddPolicy(DealerAuth.Policy, policy => policy
        .AddAuthenticationSchemes(DealerAuth.Scheme)
        .RequireAuthenticatedUser()
        .RequireClaim(DealerAuth.CustomerIdClaim));

    // [PlatformAuthenticated]: a platform token whose admin resolved live (the claim is only ever added by the
    // platform scheme's OnTokenValidated).
    options.AddPolicy(PlatformAuth.Policy, policy => policy
        .AddAuthenticationSchemes(PlatformAuth.Scheme)
        .RequireAuthenticatedUser()
        .RequireClaim(PlatformAuth.LiveClaim));
});

// Behind a reverse proxy / load balancer every request arrives from the proxy's IP, so the per-IP rate limits
// below would throttle all users together. Read the client IP from X-Forwarded-For, but only when the request
// came from a proxy we trust — otherwise anyone could pick their own IP by sending the header. Trusted by
// default: loopback only (a proxy on the same machine). Configure "ForwardedHeaders" for the host:
//   KnownProxies:  ["10.0.0.5"]          the proxy's own IPs
//   KnownNetworks: ["10.0.0.0/8"]        or its address ranges
//   TrustAllProxies: true                only if the API can't be reached except through the proxy (most PaaS)
//   ForwardLimit:  1                     proxy hops in front of the API (CDN + load balancer = 2)
var forwardedHeadersSection = builder.Configuration.GetSection("ForwardedHeaders");
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = forwardedHeadersSection.GetValue<int?>("ForwardLimit") ?? 1;

    foreach (var proxy in forwardedHeadersSection.GetSection("KnownProxies").Get<string[]>() ?? [])
    {
        options.KnownProxies.Add(System.Net.IPAddress.Parse(proxy));
    }

    foreach (var network in forwardedHeadersSection.GetSection("KnownNetworks").Get<string[]>() ?? [])
    {
        options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
    }

    if (forwardedHeadersSection.GetValue<bool>("TrustAllProxies"))
    {
        // Empty lists = accept the header from any sender.
        options.KnownProxies.Clear();
        options.KnownIPNetworks.Clear();
    }
});

// Brute-force protection for the dealer login — the system's first public-facing one, where this is
// required for v1 (docs/dealer-portal.md, Security notes). Per client IP; DealerAuthService adds a
// per-account lockout on top. Behind a reverse proxy this relies on the forwarded-headers setup above.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(DealerAuth.LoginRateLimitPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));

    // The platform console's sign-in and set-password: one person uses it, so keep it tight.
    options.AddPolicy(PlatformAuth.LoginRateLimitPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));

    // "Forgot password?" sends email; a person needs a couple of tries at most.
    options.AddPolicy(GekkoSuite.Api.Controllers.AccountSetupController.ForgotPasswordRateLimitPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));

    // The public set-password endpoints: a link secret is unguessable, but don't let anyone hammer them.
    options.AddPolicy(GekkoSuite.Api.Controllers.AccountSetupController.RateLimitPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

var app = builder.Build();

// First, so the rate limiter, logging and HTTPS redirect all see the real client IP and scheme.
app.UseForwardedHeaders();

// Top of the pipeline: catch every unhandled exception 
app.UseExceptionHandler(handler =>
{
    handler.Run(async context =>
    {
        var feature = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>();
        var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
        logger.LogError(feature?.Error, "Handling Global Unhandled exception.");

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await Task.CompletedTask;
    });
});

if (app.Environment.IsDevelopment())
{
    // exempt from the deny-by-default FallbackPolicy so the spec is reachable without a token
    app.MapOpenApi().AllowAnonymous();

    // Email previews with sample data (Services/EmailPreviews.cs): Development only, never on a deployed API.
    app.MapGet("/dev/emails", () => Results.Content(EmailPreviews.IndexPage(), "text/html; charset=utf-8")).AllowAnonymous();
    // ?org=<id> shows that organization's uploaded logo in the header (default: the local Dev Org).
    app.MapGet("/dev/emails/{key}", async (string key, Guid? org, IEmailBranding emailBranding) =>
    {
        EmailLayout.Logo? logo = org is null ? null : await emailBranding.GetLogoAsync(org.Value);
        var email = EmailPreviews.All(logo).FirstOrDefault(entry => entry.Key == key);
        return email.Key is null ? Results.NotFound() : Results.Content(email.Message.Html, "text/html; charset=utf-8");
    }).AllowAnonymous();
    app.MapGet("/dev/emails/{key}/text", (string key) =>
    {
        var email = EmailPreviews.All().FirstOrDefault(entry => entry.Key == key);
        return email.Key is null ? Results.NotFound() : Results.Text(email.Message.Text);
    }).AllowAnonymous();
}

app.UseHttpsRedirection();
app.UseRouting();

// CORS runs before authentication so preflight OPTIONS requests are answered before auth can reject them.
// Only mapped when origins were configured (registered above, before the app was built).
if (allowedOrigins.Length > 0)
{
    app.UseCors(CorsPolicyName);
}

// After routing (limits are per endpoint), before authentication (a throttled login never reaches the
// password check).
app.UseRateLimiter();

app.UseAuthentication();
app.UseMiddleware<GekkoSuite.Api.Middlewares.AuthenticationMiddleware>();
app.UseAuthorization();
app.MapControllers();

// For Azure App Service's health check (and uptime monitors): 200 when the API can reach its database, 503 when
// not. Anonymous and reveals nothing but "ok". App Service restarts an instance that keeps failing it.
app.MapGet("/health", async (Npgsql.NpgsqlDataSource dataSource, CancellationToken cancellationToken) =>
{
    try
    {
        await using var command = dataSource.CreateCommand("SELECT 1");
        await command.ExecuteScalarAsync(cancellationToken);
        return Results.Text("ok");
    }
    catch (Exception)
    {
        return Results.Text("database unreachable", statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}).AllowAnonymous();

// print the bound addresses once the server is actually listening
app.Lifetime.ApplicationStarted.Register(() =>
{
    Console.WriteLine($"Server started successfully on {string.Join(", ", app.Urls)}");
});

app.Run();
