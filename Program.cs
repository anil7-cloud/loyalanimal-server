using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using LoyalAnimal.Server.Models;
using LoyalAnimal.Server.Security;
using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Services;
using LoyalAnimal.Shared;

var builder = WebApplication.CreateBuilder(args);

// PORT
var port = Environment.GetEnvironmentVariable("PORT") ?? "5298";
var bindAddress = Environment.GetEnvironmentVariable("LOCAL_TEST_ONLY") == "1"
    ? "127.0.0.1"
    : "0.0.0.0";
builder.WebHost.UseUrls($"http://{bindAddress}:{port}");

// DATABASE
var databaseUrl = Environment.GetEnvironmentVariable("DATABASE_URL") 
    ?? Environment.GetEnvironmentVariable("DATABASE_URL1") 
    ?? Environment.GetEnvironmentVariable("DATABASE_URL2");

databaseUrl = databaseUrl?.Trim();

builder.Services.AddDbContext<AppDbContext>(options =>
{
    if (!string.IsNullOrWhiteSpace(databaseUrl))
    {
        options.UseNpgsql(ConvertDatabaseUrl(databaseUrl));
    }
    else
    {
        options.UseSqlite(
    Environment.GetEnvironmentVariable("SQLITE_DB_PATH")
    is { Length: > 0 } testDbPath
        ? $"Data Source={testDbPath}"
        : "Data Source=loyalanimal.db");
    }
});

// CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

builder.Services.AddScoped<PetService>();
builder.Services.AddHostedService<CloudinaryDeletionWorker>();
builder.Services.AddHttpClient<VerificationEmailService>();
builder.Services.AddSingleton<PetAiImageOptions>();

builder.Services.AddHttpClient<PetAiImageService>(client =>
{
    client.Timeout = System.Threading.Timeout.InfiniteTimeSpan;
})
.ConfigurePrimaryHttpMessageHandler(() =>
    new System.Net.Http.HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false
    });

builder.Services.AddHttpClient<AiVetService>();

builder.Services.AddEndpointsApiExplorer();


// JWT authentication
var jwtSecret = Environment.GetEnvironmentVariable("JWT_SECRET");

if (string.IsNullOrWhiteSpace(jwtSecret) ||
    Encoding.UTF8.GetByteCount(jwtSecret) < 32)
{
    throw new InvalidOperationException(
        "JWT_SECRET ortam değişkeni en az 32 bayt olmalıdır.");
}

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = "LoyalAnimal",
            ValidateAudience = true,
            ValidAudience = "LoyalAnimal.Mobile",
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtSecret)),
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(
        "AdminOnly",
        policy => policy.RequireRole("Admin"));
});


builder.Services.AddHostedService<
    LoyalAnimal.Server.Services.PetSitterBookingExpirationWorker>();

builder.Services.AddSingleton<LoyalAnimal.Server.Services.PetAiRequestLimiter>();

builder.Services.AddSingleton<PetAiVideoOptions>();
builder.Services.AddScoped<PetAiVideoQuotaService>();
builder.Services.AddScoped<PetAiVideoJobService>();
builder.Services.AddScoped<PetAiVideoStateService>();
builder.Services.AddScoped<PetAiVideoIdempotencyService>();
builder.Services.AddScoped<PetAiVideoAtomicRequestService>();
builder.Services.AddScoped<PetAiVideoCleanupService>();
builder.Services.AddSingleton<IPetAiVideoProvider, DisabledPetAiVideoProvider>();
builder.Services.AddHostedService<PetAiVideoExpirationWorker>();


// PAYTR PAYMENT SERVICE REGISTRATION

builder.Services.AddSingleton<
    LoyalAnimal.Server.Services.Payments.PayTrOptions>();

builder.Services.AddSingleton<
    LoyalAnimal.Server.Services.Payments.PayTrCallbackVerifier>();

builder.Services.AddSingleton<
    LoyalAnimal.Server.Services.Payments.PayTrTokenRequestBuilder>();

builder.Services.AddHttpClient<
    LoyalAnimal.Server.Services.Payments.PayTrTokenClient>(
    client =>
    {
        client.Timeout =
            System.Threading.Timeout.InfiniteTimeSpan;

        client.MaxResponseContentBufferSize = 16384;
    })
    .ConfigurePrimaryHttpMessageHandler(() =>
        new System.Net.Http.HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseDefaultCredentials = false,
            MaxConnectionsPerServer = 8,
            AutomaticDecompression =
                System.Net.DecompressionMethods.None
        })
    .RedactLoggedHeaders(_ => true);


// PAYTR CENTRAL PAYMENT REGISTRATION

builder.Services.AddScoped<
    LoyalAnimal.Server.Services.Payments.PayTrPaymentTargetService>();

builder.Services.AddScoped<
    LoyalAnimal.Server.Services.Payments.PayTrPaymentCreationService>();

builder.Services.AddScoped<
    LoyalAnimal.Server.Services.Payments.PayTrSettlementService>();

builder.Services.AddScoped<
    LoyalAnimal.Server.Services.Payments.PayTrCallbackService>();

builder.Services.AddHttpClient<
    LoyalAnimal.Server.Services.Payments.PayTrStatusClient>(
    client =>
    {
        client.Timeout =
            System.Threading.Timeout.InfiniteTimeSpan;

        client.MaxResponseContentBufferSize = 65536;
    })
    .ConfigurePrimaryHttpMessageHandler(() =>
        new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseDefaultCredentials = false,
            MaxConnectionsPerServer = 8,
            AutomaticDecompression =
                System.Net.DecompressionMethods.None
        })
    .RedactLoggedHeaders(_ => true);


// PAYTR RECONCILIATION REGISTRATION

builder.Services.AddScoped<
    LoyalAnimal.Server.Services.Payments.PayTrReconciliationService>();


// PAYTR BASKET SERVICE REGISTRATION

builder.Services.AddScoped<
    LoyalAnimal.Server.Services.Payments.PayTrBasketService>();


// PAYTR CUSTOMER SERVICE REGISTRATION

builder.Services.AddScoped<
    LoyalAnimal.Server.Services.Payments.PayTrCustomerService>();


// PAYTR CHECKOUT SERVICE REGISTRATION

builder.Services.AddScoped<
    LoyalAnimal.Server.Services.Payments.PayTrCheckoutClaimService>();

builder.Services.AddScoped<
    LoyalAnimal.Server.Services.Payments.PayTrCheckoutCompletionService>();

builder.Services.AddScoped<
    LoyalAnimal.Server.Services.Payments.PayTrCheckoutService>();


// PAYTR RECOVERY REGISTRATION
builder.Services.AddScoped<
    LoyalAnimal.Server.Services.Payments.PayTrPaymentRecoveryService>();

builder.Services.AddScoped<LoyalAnimal.Server.Services.Payments.Refunds.PayTrSandbox>();
builder.Services.AddScoped<
    LoyalAnimal.Server.Services.Payments.Idempotency.PayTrIdempotentRefundService>();

builder.Services.AddSingleton<LoyalAnimal.Server.Services.Payments.Refunds.PayTrRefundApiOptions>();
builder.Services.AddScoped<LoyalAnimal.Server.Services.Payments.Refunds.PayTrRefundReadService>();
builder.Services.AddScoped<LoyalAnimal.Server.Services.Payments.Refunds.PayTrRefundDetailService>();
builder.Services.AddScoped<LoyalAnimal.Server.Services.Payments.Idempotency.PayTrResilientRefundService>();

builder.Services.AddScoped<LoyalAnimal.Server.Services.Payments.Refunds.PayTrRefundApiReservationService>();

builder.Services.AddSingleton<LoyalAnimal.Server.Services.Payments.Transfers.PayTrTransferOptions>();

builder.Services.AddSingleton<LoyalAnimal.Server.Services.Payments.Subscriptions.StoreProviderOptions>();
builder.Services.AddScoped<LoyalAnimal.Server.Services.Payments.Subscriptions.StoreSubscriptionOwnershipService>();

builder.Services.AddSingleton<LoyalAnimal.Server.Services.Payments.Subscriptions.StoreAccountBinding>();

builder.Services.AddSingleton<LoyalAnimal.Server.Services.Payments.Subscriptions.AppleStoreApiToken>();

builder.Services.AddSingleton<LoyalAnimal.Server.Services.Payments.Subscriptions.GoogleStoreApiToken>();

builder.Services.AddScoped<LoyalAnimal.Server.Services.Payments.Subscriptions.StoreEntitlementService>();

builder.Services.AddHttpClient<LoyalAnimal.Server.Services.Payments.Subscriptions.GoogleStoreOAuthClient>(
    client => client.Timeout = TimeSpan.FromSeconds(30))
    .ConfigurePrimaryHttpMessageHandler(() =>
        new System.Net.Http.HttpClientHandler
        {
            AllowAutoRedirect = false
        }).RemoveAllLoggers();

builder.Services.AddHttpClient<LoyalAnimal.Server.Services.Payments.Subscriptions.AppleStoreTransactionClient>(
    client => client.Timeout = TimeSpan.FromSeconds(30))
    .ConfigurePrimaryHttpMessageHandler(() =>
        new System.Net.Http.HttpClientHandler
        {
            AllowAutoRedirect = false
        }).RemoveAllLoggers();

builder.Services.AddHttpClient<LoyalAnimal.Server.Services.Payments.Subscriptions.GoogleStoreTransactionClient>(
    client => client.Timeout = TimeSpan.FromSeconds(30))
    .ConfigurePrimaryHttpMessageHandler(() =>
        new System.Net.Http.HttpClientHandler
        {
            AllowAutoRedirect = false
        }).RemoveAllLoggers();

builder.Services.AddScoped<LoyalAnimal.Server.Services.Payments.Subscriptions.AppleTrustedRoot>();
builder.Services.AddScoped<LoyalAnimal.Server.Services.Payments.Subscriptions.AppleCertificateValidator>();
builder.Services.AddScoped<LoyalAnimal.Server.Services.Payments.Subscriptions.AppleJwsVerifier>();
builder.Services.AddScoped<LoyalAnimal.Server.Services.Payments.Subscriptions.ApplePurchaseVerifier>();
builder.Services.AddScoped<LoyalAnimal.Server.Services.Payments.Subscriptions.GooglePurchaseVerifier>();
builder.Services.AddScoped<LoyalAnimal.Server.Services.Payments.Subscriptions.IStorePurchaseVerifier, LoyalAnimal.Server.Services.Payments.Subscriptions.StorePurchaseVerifier>();

builder.Services.AddScoped<LoyalAnimal.Server.Services.Payments.Subscriptions.StoreSubscriptionPersistence>();
builder.Services.AddScoped<LoyalAnimal.Server.Services.Payments.Subscriptions.StorePremiumAccess>();

builder.Services.AddScoped<LoyalAnimal.Server.Services.Payments.Subscriptions.StorePurchaseCoordinator>();
builder.Services.AddSingleton<LoyalAnimal.Server.Services.Payments.Subscriptions.StorePurchaseApiOptions>();

builder.Services.AddScoped<LoyalAnimal.Server.Services.Payments.Subscriptions.StoreSubscriptionInvalidation>();


builder.Services.AddHttpClient<LoyalAnimal.Server.Services.Payments.Subscriptions.AppleSubscriptionStatusClient>(
    client => client.Timeout = TimeSpan.FromSeconds(30))
    .ConfigurePrimaryHttpMessageHandler(() =>
        new System.Net.Http.HttpClientHandler
        {
            AllowAutoRedirect = false
        })
    .RemoveAllLoggers();

builder.Services.AddScoped<LoyalAnimal.Server.Services.Payments.Subscriptions.AppleCurrentSubscriptionVerifier>();


builder.Services.AddSingleton<LoyalAnimal.Server.Services.Payments.Subscriptions.GoogleAcknowledgementOptions>();

builder.Services.AddHttpClient<LoyalAnimal.Server.Services.Payments.Subscriptions.GoogleAcknowledgementClient>(
    client => client.Timeout = TimeSpan.FromSeconds(30))
    .ConfigurePrimaryHttpMessageHandler(() =>
        new System.Net.Http.HttpClientHandler
        {
            AllowAutoRedirect = false
        })
    .RemoveAllLoggers();


builder.Services.AddScoped<
    LoyalAnimal.Server.Services.Payments.Subscriptions
        .GooglePurchaseCompletionService>();


builder.Services.AddScoped<
    LoyalAnimal.Server.Services.Payments.Subscriptions
        .GooglePaymentConfirmationService>();


builder.Services.AddScoped<
    LoyalAnimal.Server.Services.Payments.Subscriptions
        .StoreReferenceRepository>();


builder.Services.AddScoped<
    LoyalAnimal.Server.Services.Payments.Subscriptions
        .StoreRefreshCandidates>();

builder.Services.AddScoped<LoyalAnimal.Server.Services.Payments.Subscriptions.StoreLifecycleOptions>();
builder.Services.AddScoped<LoyalAnimal.Server.Services.Payments.Subscriptions.GoogleSubscriptionRefreshService>();
builder.Services.AddScoped<LoyalAnimal.Server.Services.Payments.Subscriptions.AppleSubscriptionRefreshService>();
builder.Services.AddScoped<LoyalAnimal.Server.Services.Payments.Subscriptions.StoreSubscriptionRefreshService>();


builder.Services.AddHostedService<
    LoyalAnimal.Server.Services.Payments.Subscriptions
        .StoreLifecycleWorker>();


builder.Services.AddScoped<
    LoyalAnimal.Server.Services.Payments.Subscriptions
        .AppleRevocationVerifier>();

builder.Services.AddSingleton<
    LoyalAnimal.Server.Services.Payments.Shopier.ShopierOptions>();
builder.Services.AddScoped<
    LoyalAnimal.Server.Services.Payments.Shopier.ShopierApiClient>();

var app = builder.Build();

// DB INIT
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
    await LoyalAnimal.Server.Data
        .GooglePaymentConfirmationSchema.InitializeAsync(db);

    await LoyalAnimal.Server.Data.StoreSubscriptionSchema.InitializeAsync(db);
    await LoyalAnimal.Server.Data.StoreReferenceSchema.InitializeAsync(db);
    await LoyalAnimal.Server.Data.StoreSubscriptionOwnershipSchema.InitializeAsync(db);
    await LoyalAnimal.Server.Data.PaymentSchema.InitializeAsync(db);
    await LoyalAnimal.Server.Data.PayTrTransferSchema.InitializeAsync(db);
}

// Persistent Cloudinary deletion queue.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    if (db.Database.IsNpgsql())
    {
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS "CloudinaryDeletionJobs" (
                "Id" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                "PublicIdPrefix" text NOT NULL,
                "AttemptCount" integer NOT NULL DEFAULT 0,
                "CreatedAtUtc" timestamp with time zone NOT NULL,
                "NextAttemptAtUtc" timestamp with time zone NOT NULL
            );
            """);
        db.Database.ExecuteSqlRaw("""
            ALTER TABLE "CloudinaryDeletionJobs"
            ADD COLUMN IF NOT EXISTS "LeaseOwner" text;
            ALTER TABLE "CloudinaryDeletionJobs"
            ADD COLUMN IF NOT EXISTS "LeaseExpiresAtUtc" timestamp with time zone;
            """);
    }
    else
    {
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS CloudinaryDeletionJobs (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                PublicIdPrefix TEXT NOT NULL,
                AttemptCount INTEGER NOT NULL DEFAULT 0,
                CreatedAtUtc TEXT NOT NULL,
                NextAttemptAtUtc TEXT NOT NULL
            );
            """);
        var columns = db.Database.SqlQueryRaw<string>(
            "SELECT name AS \"Value\" FROM pragma_table_info('CloudinaryDeletionJobs')")
            .ToList();
        if (!columns.Contains("LeaseOwner"))
            db.Database.ExecuteSqlRaw(
                "ALTER TABLE CloudinaryDeletionJobs ADD COLUMN LeaseOwner TEXT");
        if (!columns.Contains("LeaseExpiresAtUtc"))
            db.Database.ExecuteSqlRaw(
                "ALTER TABLE CloudinaryDeletionJobs ADD COLUMN LeaseExpiresAtUtc TEXT");
    }
}

app.UseCors("AllowAll");
app.UseAuthentication();
app.UseAuthorization();

// Moderation tables. EnsureCreated does not add new tables to an existing database.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (db.Database.IsNpgsql())
    {
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS "UserBlocks" (
                "Id" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                "BlockerUserId" integer NOT NULL,
                "BlockedUserId" integer NOT NULL,
                "CreatedAtUtc" timestamp with time zone NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_UserBlocks_Blocker_Blocked"
            ON "UserBlocks" ("BlockerUserId", "BlockedUserId");
            CREATE TABLE IF NOT EXISTS "UserReports" (
                "Id" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                "ReporterUserId" integer NOT NULL,
                "ReportedUserId" integer NOT NULL,
                "Reason" text NOT NULL,
                "Details" text NOT NULL DEFAULT '',
                "CreatedAtUtc" timestamp with time zone NOT NULL
            );
        """);
    }
    else
    {
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS UserBlocks (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                BlockerUserId INTEGER NOT NULL,
                BlockedUserId INTEGER NOT NULL,
                CreatedAtUtc TEXT NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS IX_UserBlocks_Blocker_Blocked
            ON UserBlocks (BlockerUserId, BlockedUserId);
            CREATE TABLE IF NOT EXISTS UserReports (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                ReporterUserId INTEGER NOT NULL,
                ReportedUserId INTEGER NOT NULL,
                Reason TEXT NOT NULL,
                Details TEXT NOT NULL DEFAULT '',
                CreatedAtUtc TEXT NOT NULL
            );
        """);
    }
}






// VETERINER DATABASE TABLES
// EnsureCreated mevcut veritabanina yeni tablo eklemez.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    if (db.Database.IsNpgsql())
    {
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS "VetClinics" (
                "Id" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                "OwnerUserId" integer NOT NULL,
                "Name" text NOT NULL,
                "VeterinarianName" text NOT NULL,
                "City" text NOT NULL,
                "Address" text NOT NULL,
                "Phone" text NOT NULL,
                "Description" text NOT NULL DEFAULT '',
                "IsApproved" boolean NOT NULL DEFAULT FALSE,
                "IsActive" boolean NOT NULL DEFAULT TRUE,
                "CreatedAtUtc" timestamp with time zone NOT NULL
            );

            CREATE UNIQUE INDEX IF NOT EXISTS "IX_VetClinics_OwnerUserId"
            ON "VetClinics" ("OwnerUserId");
        """);
    }
    else
    {
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS VetClinics (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                OwnerUserId INTEGER NOT NULL,
                Name TEXT NOT NULL,
                VeterinarianName TEXT NOT NULL,
                City TEXT NOT NULL,
                Address TEXT NOT NULL,
                Phone TEXT NOT NULL,
                Description TEXT NOT NULL DEFAULT '',
                IsApproved INTEGER NOT NULL DEFAULT 0,
                IsActive INTEGER NOT NULL DEFAULT 1,
                CreatedAtUtc TEXT NOT NULL
            );

            CREATE UNIQUE INDEX IF NOT EXISTS IX_VetClinics_OwnerUserId
            ON VetClinics (OwnerUserId);
        """);
    }
}

// PETSHOP DATABASE TABLES
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    if (db.Database.IsNpgsql())
    {
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS "Shops" (
                "Id" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                "OwnerUserId" integer NOT NULL,
                "Name" text NOT NULL,
                "Description" text NOT NULL DEFAULT '',
                "City" text NOT NULL,
                "LogoUrl" text NOT NULL DEFAULT '',
                "IsApproved" boolean NOT NULL DEFAULT FALSE,
                "IsActive" boolean NOT NULL DEFAULT TRUE,
                "CreatedAtUtc" timestamp with time zone NOT NULL
            );

            CREATE UNIQUE INDEX IF NOT EXISTS "IX_Shops_OwnerUserId"
            ON "Shops" ("OwnerUserId");

            CREATE TABLE IF NOT EXISTS "Products" (
                "Id" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                "ShopId" integer NOT NULL,
                "Name" text NOT NULL,
                "Description" text NOT NULL DEFAULT '',
                "Category" text NOT NULL DEFAULT '',
                "Price" numeric(12,2) NOT NULL,
                "Stock" integer NOT NULL DEFAULT 0,
                "ImageUrl" text NOT NULL DEFAULT '',
                "IsActive" boolean NOT NULL DEFAULT TRUE,
                "CreatedAtUtc" timestamp with time zone NOT NULL
            );

            CREATE INDEX IF NOT EXISTS "IX_Products_ShopId"
            ON "Products" ("ShopId");
        """);
    }
    else
    {
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS Shops (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                OwnerUserId INTEGER NOT NULL,
                Name TEXT NOT NULL,
                Description TEXT NOT NULL DEFAULT '',
                City TEXT NOT NULL,
                LogoUrl TEXT NOT NULL DEFAULT '',
                IsApproved INTEGER NOT NULL DEFAULT 0,
                IsActive INTEGER NOT NULL DEFAULT 1,
                CreatedAtUtc TEXT NOT NULL
            );

            CREATE UNIQUE INDEX IF NOT EXISTS IX_Shops_OwnerUserId
            ON Shops (OwnerUserId);

            CREATE TABLE IF NOT EXISTS Products (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                ShopId INTEGER NOT NULL,
                Name TEXT NOT NULL,
                Description TEXT NOT NULL DEFAULT '',
                Category TEXT NOT NULL DEFAULT '',
                Price TEXT NOT NULL,
                Stock INTEGER NOT NULL DEFAULT 0,
                ImageUrl TEXT NOT NULL DEFAULT '',
                IsActive INTEGER NOT NULL DEFAULT 1,
                CreatedAtUtc TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS IX_Products_ShopId
            ON Products (ShopId);
        """);
    }
}


// PRODUCT APPROVAL COLUMN FIX
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    if (db.Database.IsNpgsql())
    {
        db.Database.ExecuteSqlRaw("""
            ALTER TABLE "Products"
            ADD COLUMN IF NOT EXISTS "IsApproved" boolean NOT NULL DEFAULT FALSE;
        """);
    }
    else
    {
        var connection = db.Database.GetDbConnection();
        db.Database.OpenConnection();

        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA table_info(Products)";
        using var reader = command.ExecuteReader();

        bool exists = false;
        while (reader.Read())
        {
            if (reader.GetString(1) == "IsApproved")
            {
                exists = true;
                break;
            }
        }

        reader.Close();

        if (!exists)
        {
            db.Database.ExecuteSqlRaw(
                "ALTER TABLE Products ADD COLUMN IsApproved INTEGER NOT NULL DEFAULT 0");
        }
    }
}


// PETSHOP CART DATABASE TABLE
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    if (db.Database.IsNpgsql())
    {
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS "CartItems" (
                "Id" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                "UserId" integer NOT NULL,
                "ProductId" integer NOT NULL,
                "Quantity" integer NOT NULL DEFAULT 1,
                "CreatedAtUtc" timestamp with time zone NOT NULL,
                CONSTRAINT "CK_CartItems_Quantity" CHECK ("Quantity" > 0)
            );

            CREATE UNIQUE INDEX IF NOT EXISTS "IX_CartItems_UserId_ProductId"
            ON "CartItems" ("UserId", "ProductId");
        """);
    }
    else
    {
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS CartItems (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                UserId INTEGER NOT NULL,
                ProductId INTEGER NOT NULL,
                Quantity INTEGER NOT NULL DEFAULT 1 CHECK (Quantity > 0),
                CreatedAtUtc TEXT NOT NULL
            );

            CREATE UNIQUE INDEX IF NOT EXISTS IX_CartItems_UserId_ProductId
            ON CartItems (UserId, ProductId);
        """);
    }
}


// PETSHOP ORDERS DATABASE TABLE
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    if (db.Database.IsNpgsql())
    {
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS "Orders" (
                "Id" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                "UserId" integer NOT NULL,
                "TotalAmount" numeric(12,2) NOT NULL DEFAULT 0,
                "Status" text NOT NULL DEFAULT 'Pending',
                "ShippingFullName" text NOT NULL DEFAULT '',
                "ShippingPhone" text NOT NULL DEFAULT '',
                "ShippingAddress" text NOT NULL DEFAULT '',
                "ShippingCity" text NOT NULL DEFAULT '',
                "ShippingDistrict" text NOT NULL DEFAULT '',
                "PaymentStatus" text NOT NULL DEFAULT 'Unpaid',
                "CreatedAtUtc" timestamp with time zone NOT NULL,
                CONSTRAINT "CK_Orders_TotalAmount"
                    CHECK ("TotalAmount" >= 0)
            );

            CREATE INDEX IF NOT EXISTS "IX_Orders_UserId"
            ON "Orders" ("UserId");
        """);
    }
    else
    {
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS Orders (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                UserId INTEGER NOT NULL,
                TotalAmount TEXT NOT NULL DEFAULT '0',
                Status TEXT NOT NULL DEFAULT 'Pending',
                ShippingFullName TEXT NOT NULL DEFAULT '',
                ShippingPhone TEXT NOT NULL DEFAULT '',
                ShippingAddress TEXT NOT NULL DEFAULT '',
                ShippingCity TEXT NOT NULL DEFAULT '',
                ShippingDistrict TEXT NOT NULL DEFAULT '',
                PaymentStatus TEXT NOT NULL DEFAULT 'Unpaid',
                CreatedAtUtc TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS IX_Orders_UserId
            ON Orders (UserId);
        """);
    }
}


// PETSHOP ORDER ITEMS DATABASE TABLE
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    if (db.Database.IsNpgsql())
    {
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS "OrderItems" (
                "Id" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                "OrderId" integer NOT NULL,
                "ProductId" integer NOT NULL,
                "ShopId" integer NOT NULL,
                "ProductName" text NOT NULL DEFAULT '',
                "Quantity" integer NOT NULL,
                "UnitPrice" numeric(12,2) NOT NULL,
                "TotalPrice" numeric(12,2) NOT NULL,
                CONSTRAINT "FK_OrderItems_Orders"
                    FOREIGN KEY ("OrderId")
                    REFERENCES "Orders" ("Id"),
                CONSTRAINT "CK_OrderItems_Quantity"
                    CHECK ("Quantity" > 0),
                CONSTRAINT "CK_OrderItems_UnitPrice"
                    CHECK ("UnitPrice" >= 0),
                CONSTRAINT "CK_OrderItems_TotalPrice"
                    CHECK ("TotalPrice" >= 0)
            );

            CREATE INDEX IF NOT EXISTS "IX_OrderItems_OrderId"
            ON "OrderItems" ("OrderId");

            CREATE INDEX IF NOT EXISTS "IX_OrderItems_ShopId"
            ON "OrderItems" ("ShopId");
        """);
    }
    else
    {
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS OrderItems (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                OrderId INTEGER NOT NULL,
                ProductId INTEGER NOT NULL,
                ShopId INTEGER NOT NULL,
                ProductName TEXT NOT NULL DEFAULT '',
                Quantity INTEGER NOT NULL CHECK (Quantity > 0),
                UnitPrice TEXT NOT NULL,
                TotalPrice TEXT NOT NULL,
                FOREIGN KEY (OrderId) REFERENCES Orders(Id)
            );

            CREATE INDEX IF NOT EXISTS IX_OrderItems_OrderId
            ON OrderItems (OrderId);

            CREATE INDEX IF NOT EXISTS IX_OrderItems_ShopId
            ON OrderItems (ShopId);
        """);
    }
}

// Add email-verification columns without deleting existing users.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    if (db.Database.IsNpgsql())
    {
        db.Database.ExecuteSqlRaw("""
            ALTER TABLE "Users"
            ADD COLUMN IF NOT EXISTS "IsAdmin" boolean NOT NULL DEFAULT FALSE;

            ALTER TABLE "Users"
            ADD COLUMN IF NOT EXISTS "IsEmailVerified" boolean NOT NULL DEFAULT FALSE;

            ALTER TABLE "Users"
            ADD COLUMN IF NOT EXISTS "EmailVerificationTokenHash" text NULL;

            ALTER TABLE "Users"
            ADD COLUMN IF NOT EXISTS "EmailVerificationExpiresAtUtc"
            timestamp with time zone NULL;

            ALTER TABLE "Users"
            ADD COLUMN IF NOT EXISTS "EmailVerificationLastSentAtUtc"
            timestamp with time zone NULL;
        """);
    }
    else
    {
        var columns = db.Database
            .SqlQueryRaw<string>("SELECT name AS \"Value\" FROM pragma_table_info('Users')")
            .ToList();

        if (!columns.Contains("IsAdmin"))
        {
            db.Database.ExecuteSqlRaw("""
                ALTER TABLE Users
                ADD COLUMN IsAdmin INTEGER NOT NULL DEFAULT 0;
            """);
        }

        if (!columns.Contains("IsEmailVerified"))
        {
            db.Database.ExecuteSqlRaw("""
                ALTER TABLE Users
                ADD COLUMN IsEmailVerified INTEGER NOT NULL DEFAULT 0;
            """);
        }

        if (!columns.Contains("EmailVerificationTokenHash"))
        {
            db.Database.ExecuteSqlRaw("""
                ALTER TABLE Users
                ADD COLUMN EmailVerificationTokenHash TEXT NULL;
            """);
        }

        if (!columns.Contains("EmailVerificationExpiresAtUtc"))
        {
            db.Database.ExecuteSqlRaw("""
                ALTER TABLE Users
                ADD COLUMN EmailVerificationExpiresAtUtc TEXT NULL;
            """);
        }

        if (!columns.Contains("EmailVerificationLastSentAtUtc"))
        {
            db.Database.ExecuteSqlRaw("""
                ALTER TABLE Users
                ADD COLUMN EmailVerificationLastSentAtUtc TEXT NULL;
            """);
        }
    }
}


// Unique index for non-empty email addresses.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    if (db.Database.IsNpgsql())
    {
        db.Database.ExecuteSqlRaw("""
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_Users_Email_Normalized"
            ON "Users" (LOWER(TRIM("Email")))
            WHERE "Email" IS NOT NULL AND TRIM("Email") <> '';
        """);
    }
    else
    {
        db.Database.ExecuteSqlRaw("""
            CREATE UNIQUE INDEX IF NOT EXISTS IX_Users_Email_Normalized
            ON Users (LOWER(TRIM(Email)))
            WHERE Email IS NOT NULL AND TRIM(Email) <> '';
        """);
    }
}

// Pet contact requests. EnsureCreated does not add tables to an existing DB.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    if (db.Database.IsNpgsql())
    {
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS "PetContactRequests" (
                "Id" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                "PetId" integer NOT NULL,
                "RequesterUserId" integer NOT NULL,
                "OwnerUserId" integer NOT NULL,
                "Status" text NOT NULL DEFAULT 'Pending',
                "CreatedAtUtc" timestamp with time zone NOT NULL,
                "RespondedAtUtc" timestamp with time zone NULL
            );

            CREATE INDEX IF NOT EXISTS "IX_PetContactRequests_Owner_Status"
            ON "PetContactRequests" ("OwnerUserId", "Status");
        """);
    }
    else
    {
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS PetContactRequests (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                PetId INTEGER NOT NULL,
                RequesterUserId INTEGER NOT NULL,
                OwnerUserId INTEGER NOT NULL,
                Status TEXT NOT NULL DEFAULT 'Pending',
                CreatedAtUtc TEXT NOT NULL,
                RespondedAtUtc TEXT NULL
            );

            CREATE INDEX IF NOT EXISTS IX_PetContactRequests_Owner_Status
            ON PetContactRequests (OwnerUserId, Status);
        """);
    }
}

// Lost pet listings. EnsureCreated does not add tables to an existing DB.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    if (db.Database.IsNpgsql())
    {
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS "LostPetListings" (
                "Id" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                "OwnerUserId" integer NOT NULL,
                "PetName" text NOT NULL,
                "PetType" text NOT NULL,
                "Breed" text NOT NULL,
                "City" text NOT NULL,
                "District" text NOT NULL,
                "Description" text NOT NULL,
                "PhotoUrl" text NOT NULL,
                "ContactInfo" text NOT NULL,
                "LostAtUtc" timestamp with time zone NOT NULL,
                "IsFound" boolean NOT NULL DEFAULT FALSE,
                "CreatedAtUtc" timestamp with time zone NOT NULL
            );

            CREATE INDEX IF NOT EXISTS "IX_LostPetListings_OwnerUserId"
            ON "LostPetListings" ("OwnerUserId");
        """);
    }
    else
    {
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS LostPetListings (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                OwnerUserId INTEGER NOT NULL,
                PetName TEXT NOT NULL,
                PetType TEXT NOT NULL,
                Breed TEXT NOT NULL,
                City TEXT NOT NULL,
                District TEXT NOT NULL,
                Description TEXT NOT NULL,
                PhotoUrl TEXT NOT NULL,
                ContactInfo TEXT NOT NULL,
                LostAtUtc TEXT NOT NULL,
                IsFound INTEGER NOT NULL DEFAULT 0,
                CreatedAtUtc TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS IX_LostPetListings_OwnerUserId
            ON LostPetListings (OwnerUserId);
        """);
    }
}

// DEBUG DB
// PETSHOP SHOP ORDER FULFILLMENT TABLES
// Each shop manages its own fulfillment status independently.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    if (db.Database.IsNpgsql())
    {
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS "ShopOrderFulfillments" (
                "Id" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                "OrderId" integer NOT NULL,
                "ShopId" integer NOT NULL,
                "Status" text NOT NULL DEFAULT 'Pending',
                "TrackingNumber" text NOT NULL DEFAULT '',
                "UpdatedAtUtc" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
                CONSTRAINT "UQ_ShopOrderFulfillments_Order_Shop"
                    UNIQUE ("OrderId", "ShopId")
            );
            """);
    }
    else
    {
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS ShopOrderFulfillments (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                OrderId INTEGER NOT NULL,
                ShopId INTEGER NOT NULL,
                Status TEXT NOT NULL DEFAULT 'Pending',
                TrackingNumber TEXT NOT NULL DEFAULT '',
                UpdatedAtUtc TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
                UNIQUE (OrderId, ShopId)
            );
            """);
    }
}

// VET APPOINTMENT TABLE INIT
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    if (db.Database.IsNpgsql())
    {
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS "VetAppointments" (
                "Id" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                "ClinicId" integer NOT NULL,
                "PetId" integer NOT NULL,
                "UserId" integer NOT NULL,
                "AppointmentDateUtc" timestamp with time zone NOT NULL,
                "Reason" text NOT NULL DEFAULT '',
                "Status" text NOT NULL DEFAULT 'Pending',
                "CreatedAtUtc" timestamp with time zone NOT NULL
            );

            CREATE INDEX IF NOT EXISTS "IX_VetAppointments_Clinic_Date"
            ON "VetAppointments" ("ClinicId", "AppointmentDateUtc");

            CREATE INDEX IF NOT EXISTS "IX_VetAppointments_User"
            ON "VetAppointments" ("UserId");
            """);
    }
    else if (db.Database.IsSqlite())
    {
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS VetAppointments (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                ClinicId INTEGER NOT NULL,
                PetId INTEGER NOT NULL,
                UserId INTEGER NOT NULL,
                AppointmentDateUtc TEXT NOT NULL,
                Reason TEXT NOT NULL DEFAULT '',
                Status TEXT NOT NULL DEFAULT 'Pending',
                CreatedAtUtc TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS IX_VetAppointments_Clinic_Date
            ON VetAppointments (ClinicId, AppointmentDateUtc);

            CREATE INDEX IF NOT EXISTS IX_VetAppointments_User
            ON VetAppointments (UserId);
            """);
    }
}

// PET VACCINATION TABLE INIT
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    if (db.Database.IsNpgsql())
    {
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS "PetVaccinations" (
                "Id" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                "PetId" integer NOT NULL,
                "OwnerUserId" integer NOT NULL,
                "VaccineName" text NOT NULL,
                "VaccinationDateUtc" timestamp with time zone NOT NULL,
                "NextDueDateUtc" timestamp with time zone NULL,
                "VeterinarianName" text NOT NULL DEFAULT '',
                "Notes" text NOT NULL DEFAULT '',
                "CreatedAtUtc" timestamp with time zone NOT NULL
            );

            CREATE INDEX IF NOT EXISTS "IX_PetVaccinations_Owner_Pet"
            ON "PetVaccinations" ("OwnerUserId", "PetId");
            """);
    }
    else
    {
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS PetVaccinations (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                PetId INTEGER NOT NULL,
                OwnerUserId INTEGER NOT NULL,
                VaccineName TEXT NOT NULL,
                VaccinationDateUtc TEXT NOT NULL,
                NextDueDateUtc TEXT NULL,
                VeterinarianName TEXT NOT NULL DEFAULT '',
                Notes TEXT NOT NULL DEFAULT '',
                CreatedAtUtc TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS IX_PetVaccinations_Owner_Pet
            ON PetVaccinations (OwnerUserId, PetId);
            """);
    }
}


// PET SITTER DATABASE INITIALIZATION
using (var sitterScope = app.Services.CreateScope())
{
    var sitterDb = sitterScope.ServiceProvider
        .GetRequiredService<AppDbContext>();


    var videoTableExists = false;

    var schemaConnection =
        sitterDb.Database.GetDbConnection();

    await sitterDb.Database.OpenConnectionAsync();

    try
    {
        await using var command =
            schemaConnection.CreateCommand();

        if (sitterDb.Database.ProviderName ==
            "Microsoft.EntityFrameworkCore.Sqlite")
        {
            command.CommandText =
                "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='PetAiVideoJobs'";
        }
        else if (sitterDb.Database.ProviderName ==
            "Npgsql.EntityFrameworkCore.PostgreSQL")
        {
            command.CommandText =
                """SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = current_schema() AND table_name = 'PetAiVideoJobs'""";
        }
        else
        {
            throw new InvalidOperationException(
                "Unsupported database provider.");
        }

        videoTableExists =
            Convert.ToInt64(
                await command.ExecuteScalarAsync()) > 0;
    }
    finally
    {
        await sitterDb.Database.CloseConnectionAsync();
    }

    if (videoTableExists)
    {
        await LoyalAnimal.Server.Data
            .PetAiVideoSchemaUpgradeService
            .UpgradeAsync(sitterDb);
    }

    using var sitterSchemaTransaction =
        sitterDb.Database.BeginTransaction();

    foreach (var sql in
        LoyalAnimal.Server.Data.PetSitterSchema
            .GenerateCommands(sitterDb))
    {
        sitterDb.Database.ExecuteSqlRaw(sql);
    }

    sitterSchemaTransaction.Commit();
}



// PAYTR DATABASE INITIALIZATION

await LoyalAnimal.Server.Services.Payments
    .PayTrSchemaInitializer.InitializeAsync(app.Services);


// PAYTR ENDPOINT REGISTRATION

LoyalAnimal.Server.Services.Payments
    .PayTrPaymentEndpoints.MapPayTrPaymentEndpoints(app);

// PET SITTER PUBLIC LIST
app.MapGet("/pet-sitters", async (
    AppDbContext db,
    string? city,
    string? district,
    int? page,
    int? pageSize) =>
{
    var currentPage = page ?? 1;
    var size = pageSize ?? 20;

    if (currentPage < 1 || currentPage > 10000 ||
        size < 1 || size > 100)
        return Results.BadRequest();

    city = city?.Trim();
    district = district?.Trim();

    if ((city?.Length ?? 0) > 100 ||
        (district?.Length ?? 0) > 100)
        return Results.BadRequest();

    var query = db.PetSitters.AsNoTracking()
        .Where(x => x.IsApproved && x.IsActive);

    if (!string.IsNullOrWhiteSpace(city))
        query = query.Where(x => x.City == city);

    if (!string.IsNullOrWhiteSpace(district))
        query = query.Where(x => x.District == district);

    var total = await query.CountAsync();

    var items = await query
        .OrderByDescending(x => x.CreatedAtUtc)
        .ThenByDescending(x => x.Id)
        .Skip((currentPage - 1) * size)
        .Take(size)
        .Select(x => new
        {
            x.Id,
            x.DisplayName,
            x.Description,
            x.City,
            x.District,
            x.PhotoUrl,
            x.ExperienceYears
        })
        .ToListAsync();

    return Results.Ok(new
    {
        items,
        total,
        page = currentPage,
        pageSize = size
    });
});

// PET SITTER DETAILS
app.MapGet("/pet-sitters/{sitterId:int}", async (
    int sitterId,
    AppDbContext db) =>
{
    var sitter = await db.PetSitters
        .AsNoTracking()
        .Where(x =>
            x.Id == sitterId &&
            x.IsApproved &&
            x.IsActive)
        .Select(x => new
        {
            x.Id,
            x.DisplayName,
            x.Description,
            x.City,
            x.District,
            x.PhotoUrl,
            x.ExperienceYears
        })
        .FirstOrDefaultAsync();

    if (sitter == null)
        return Results.NotFound();

    var services = await db.PetSitterServices
        .AsNoTracking()
        .Where(x =>
            x.PetSitterId == sitterId &&
            x.IsActive)
        .Select(x => new
        {
            x.Id,
            x.ServiceType,
            x.Description,
            x.DurationMinutes,
            x.Price,
            x.Currency
        })
        .ToListAsync();

    return Results.Ok(new
    {
        sitter,
        services
    });
});

// MY PET SITTER PROFILE
app.MapGet("/pet-sitters/mine", async (
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var sitter = await db.PetSitters
        .AsNoTracking()
        .FirstOrDefaultAsync(x =>
            x.OwnerUserId == userId.Value);

    if (sitter == null)
        return Results.NotFound();

    return Results.Ok(sitter);
}).RequireAuthorization();

// PET SITTER APPLICATION
app.MapPost("/pet-sitters", async (
    LoyalAnimal.Shared.PetSitter input,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var name = input.DisplayName?.Trim() ?? "";
    var description = input.Description?.Trim() ?? "";
    var city = input.City?.Trim() ?? "";
    var district = input.District?.Trim() ?? "";

    if (name.Length < 2 || name.Length > 150 ||
        description.Length < 10 ||
        description.Length > 3000 ||
        city.Length < 2 || city.Length > 100 ||
        district.Length < 2 || district.Length > 100 ||
        input.ExperienceYears < 0 ||
        input.ExperienceYears > 80)
    {
        return Results.BadRequest(new
        {
            message = "Gecersiz basvuru bilgileri."
        });
    }

    if (!await db.Users.AnyAsync(x =>
        x.Id == userId.Value))
        return Results.Unauthorized();

    if (await db.PetSitters.AnyAsync(x =>
        x.OwnerUserId == userId.Value))
    {
        return Results.Conflict(new
        {
            message = "Bakici profiliniz zaten mevcut."
        });
    }

    var sitter = new LoyalAnimal.Shared.PetSitter
    {
        OwnerUserId = userId.Value,
        DisplayName = name,
        Description = description,
        City = city,
        District = district,
        ExperienceYears = input.ExperienceYears,
        PhotoUrl = "",
        IsApproved = false,
        IsActive = false,
        CreatedAtUtc = DateTime.UtcNow
    };

    db.PetSitters.Add(sitter);

    try
    {
        await db.SaveChangesAsync();
    }
    catch (Microsoft.EntityFrameworkCore.DbUpdateException ex)
        when (
            ex.InnerException is Npgsql.PostgresException pg
                && pg.SqlState == "23505"
            ||
            ex.InnerException is Microsoft.Data.Sqlite.SqliteException sq
                && sq.SqliteExtendedErrorCode == 2067)
    {
        return Results.Conflict(new
        {
            message = "Bakici profili zaten mevcut."
        });
    }

    return Results.Created(
        $"/pet-sitters/mine",
        new
        {
            sitter.Id,
            sitter.IsApproved,
            sitter.IsActive,
            message = "Basvurunuz onay bekliyor."
        });
}).RequireAuthorization();


// PET SITTER ADMIN AUTHORIZATION
async Task<bool> IsPetSitterAdminAsync(
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal)
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    return userId.HasValue &&
        await db.Users.AnyAsync(x =>
            x.Id == userId.Value && x.IsAdmin);
}

// PENDING PET SITTER APPLICATIONS
app.MapGet("/admin/pet-sitters/pending", async (
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal,
    int? page,
    int? pageSize) =>
{
    if (!await IsPetSitterAdminAsync(db, principal))
        return Results.Forbid();

    var currentPage = page ?? 1;
    var size = pageSize ?? 20;

    if (currentPage < 1 || currentPage > 10000 ||
        size < 1 || size > 100)
        return Results.BadRequest();

    var query = db.PetSitters
        .AsNoTracking()
        .Where(x => !x.IsApproved && !x.IsActive);

    var total = await query.CountAsync();

    var items = await query
        .OrderBy(x => x.CreatedAtUtc)
        .ThenBy(x => x.Id)
        .Skip((currentPage - 1) * size)
        .Take(size)
        .ToListAsync();

    return Results.Ok(new
    {
        items,
        total,
        page = currentPage,
        pageSize = size
    });
}).RequireAuthorization();

// APPROVE PET SITTER
app.MapPost(
    "/admin/pet-sitters/{sitterId:int}/approve",
    async (
        int sitterId,
        AppDbContext db,
        System.Security.Claims.ClaimsPrincipal principal) =>
{
    if (!await IsPetSitterAdminAsync(db, principal))
        return Results.Forbid();

    var updated = await db.PetSitters
        .Where(x =>
            x.Id == sitterId &&
            !x.IsApproved &&
            !x.IsActive)
        .ExecuteUpdateAsync(setters => setters
            .SetProperty(x => x.IsApproved, true)
            .SetProperty(x => x.IsActive, true));

    if (updated == 0)
    {
        if (!await db.PetSitters.AnyAsync(
            x => x.Id == sitterId))
            return Results.NotFound();

        return Results.Conflict(new
        {
            message = "Basvuru onaylanabilir durumda degil."
        });
    }

    return Results.Ok(new
    {
        success = true,
        sitterId,
        isApproved = true,
        isActive = true
    });
}).RequireAuthorization();

// REJECT PET SITTER APPLICATION
app.MapPost(
    "/admin/pet-sitters/{sitterId:int}/reject",
    async (
        int sitterId,
        AppDbContext db,
        System.Security.Claims.ClaimsPrincipal principal) =>
{
    if (!await IsPetSitterAdminAsync(db, principal))
        return Results.Forbid();

    await using var transaction =
        await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable);

    var sitter = await db.PetSitters
        .FirstOrDefaultAsync(x => x.Id == sitterId);

    if (sitter == null)
        return Results.NotFound();

    if (sitter.IsApproved || sitter.IsActive)
        return Results.Conflict(new
        {
            message = "Sadece bekleyen basvurular reddedilebilir."
        });

    var hasDependencies =
        await db.PetSitterServices.AnyAsync(
            x => x.PetSitterId == sitterId) ||
        await db.PetSitterAvailabilities.AnyAsync(
            x => x.PetSitterId == sitterId) ||
        await db.PetSitterBookings.AnyAsync(
            x => x.PetSitterId == sitterId) ||
        await db.PetSitterReviews.AnyAsync(
            x => x.PetSitterId == sitterId) ||
        await db.PetWalkSessions.AnyAsync(
            x => x.PetSitterId == sitterId);

    if (hasDependencies ||
        !string.IsNullOrWhiteSpace(sitter.PhotoUrl))
        return Results.Conflict(new
        {
            message = "Bagli kayitlar nedeniyle basvuru silinemedi."
        });

    var deleted = await db.PetSitters
        .Where(x =>
            x.Id == sitterId &&
            !x.IsApproved &&
            !x.IsActive)
        .ExecuteDeleteAsync();

    if (deleted != 1)
        return Results.Conflict();

    await transaction.CommitAsync();

    return Results.Ok(new
    {
        success = true,
        sitterId,
        message = "Basvuru reddedildi."
    });
}).RequireAuthorization();


// PET SITTER SERVICE VALIDATION
bool IsValidPetSitterService(
    LoyalAnimal.Shared.PetSitterService input)
{
    var type = input.ServiceType?.Trim() ?? "";
    var description = input.Description?.Trim() ?? "";

    return new[]
    {
        "DogWalking",
        "HomeVisit",
        "PetSitting",
        "DayCare",
        "OvernightCare"
    }.Contains(type)
        && description.Length <= 2000
        && input.DurationMinutes >= 15
        && input.DurationMinutes <= 10080
        && input.Price >= 1m
        && input.Price <= 1000000m
        && decimal.Round(input.Price, 2) == input.Price
        && string.Equals(
            input.Currency?.Trim(),
            "TRY",
            StringComparison.OrdinalIgnoreCase);
}

// MY PET SITTER SERVICES
app.MapGet("/pet-sitters/services/mine", async (
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var services = await db.PetSitterServices
        .AsNoTracking()
        .Where(x => db.PetSitters.Any(s =>
            s.Id == x.PetSitterId &&
            s.OwnerUserId == userId.Value))
        .OrderByDescending(x => x.Id)
        .ToListAsync();

    return Results.Ok(services);
}).RequireAuthorization();

// CREATE PET SITTER SERVICE
app.MapPost("/pet-sitters/services", async (
    LoyalAnimal.Shared.PetSitterService input,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    if (!IsValidPetSitterService(input))
        return Results.BadRequest(new
        {
            message = "Gecersiz hizmet bilgileri."
        });

    var sitter = await db.PetSitters
        .FirstOrDefaultAsync(x =>
            x.OwnerUserId == userId.Value &&
            x.IsApproved &&
            x.IsActive);

    if (sitter == null)
        return Results.Forbid();

    var service = new LoyalAnimal.Shared.PetSitterService
    {
        PetSitterId = sitter.Id,
        ServiceType = input.ServiceType.Trim(),
        Description = input.Description?.Trim() ?? "",
        DurationMinutes = input.DurationMinutes,
        Price = input.Price,
        Currency = "TRY",
        IsActive = true
    };

    db.PetSitterServices.Add(service);

    await db.SaveChangesAsync();

    return Results.Created(
        "/pet-sitters/services/mine",
        service);
}).RequireAuthorization();

// UPDATE PET SITTER SERVICE
app.MapPut("/pet-sitters/services/{serviceId:int}", async (
    int serviceId,
    LoyalAnimal.Shared.PetSitterService input,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    if (!IsValidPetSitterService(input))
        return Results.BadRequest(new
        {
            message = "Gecersiz hizmet bilgileri."
        });

    var type = input.ServiceType.Trim();
    var description = input.Description?.Trim() ?? "";

    var updated = await db.PetSitterServices
        .Where(x =>
            x.Id == serviceId &&
            db.PetSitters.Any(s =>
                s.Id == x.PetSitterId &&
                s.OwnerUserId == userId.Value &&
                s.IsApproved &&
                s.IsActive) &&
            (!db.PetSitterBookings.Any(b =>
                b.ServiceId == x.Id) ||
             (x.ServiceType == type &&
              x.Description == description &&
              x.DurationMinutes == input.DurationMinutes &&
              x.Price == input.Price &&
              x.Currency == "TRY")))
        .ExecuteUpdateAsync(setters => setters
            .SetProperty(x => x.ServiceType, type)
            .SetProperty(x => x.Description, description)
            .SetProperty(x => x.DurationMinutes,
                input.DurationMinutes)
            .SetProperty(x => x.Price, input.Price)
            .SetProperty(x => x.Currency, "TRY")
            .SetProperty(x => x.IsActive, input.IsActive));

    if (updated == 0)
    {
        var owned = await db.PetSitterServices
            .AnyAsync(x =>
                x.Id == serviceId &&
                db.PetSitters.Any(s =>
                    s.Id == x.PetSitterId &&
                    s.OwnerUserId == userId.Value &&
                    s.IsApproved &&
                    s.IsActive));

        if (!owned)
            return Results.NotFound();

        var historicalBooking =
            await db.PetSitterBookings.AnyAsync(b =>
                b.ServiceId == serviceId);

        if (historicalBooking)
            return Results.Conflict(new
            {
                message =
                    "Rezervasyonu bulunan hizmetin bilgileri degistirilemez. Yeni hizmet olusturabilirsiniz."
            });

        return Results.Conflict();
    }

    return Results.Ok(new
    {
        success = true,
        serviceId
    });

}).RequireAuthorization();

// DEACTIVATE PET SITTER SERVICE
app.MapDelete("/pet-sitters/services/{serviceId:int}", async (
    int serviceId,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var updated = await db.PetSitterServices
        .Where(x =>
            x.Id == serviceId &&
            db.PetSitters.Any(s =>
                s.Id == x.PetSitterId &&
                s.OwnerUserId == userId.Value))
        .ExecuteUpdateAsync(setters => setters
            .SetProperty(x => x.IsActive, false));

    if (updated == 0)
        return Results.NotFound();

    return Results.Ok(new
    {
        success = true,
        serviceId,
        isActive = false
    });
}).RequireAuthorization();


// PUBLIC PET SITTER AVAILABILITY
app.MapGet(
    "/pet-sitters/{sitterId:int}/availability",
    async (
        int sitterId,
        AppDbContext db) =>
{
    if (!await db.PetSitters.AnyAsync(x =>
        x.Id == sitterId &&
        x.IsApproved &&
        x.IsActive))
        return Results.NotFound();

    var now = DateTime.UtcNow;
    var limit = now.AddDays(90);

    var windows = await db.PetSitterAvailabilities
        .AsNoTracking()
        .Where(x =>
            x.PetSitterId == sitterId &&
            x.IsAvailable &&
            x.EndAtUtc > now &&
            x.StartAtUtc < limit)
        .OrderBy(x => x.StartAtUtc)
        .Take(500)
        .ToListAsync();

    var bookings = await db.PetSitterBookings
        .AsNoTracking()
        .Where(x =>
            x.PetSitterId == sitterId &&
            x.Status != "Cancelled" &&
            x.Status != "Rejected" &&
            x.EndAtUtc > now &&
            x.StartAtUtc < limit)
        .OrderBy(x => x.StartAtUtc)
        .Select(x => new
        {
            x.StartAtUtc,
            x.EndAtUtc
        })
        .ToListAsync();

    var freeWindows = new List<(
        int Id,
        DateTime StartAtUtc,
        DateTime EndAtUtc)>();

    foreach (var window in windows)
    {
        var cursor = window.StartAtUtc > now
            ? window.StartAtUtc
            : now;

        var end = window.EndAtUtc < limit
            ? window.EndAtUtc
            : limit;

        foreach (var booking in bookings)
        {
            if (booking.EndAtUtc <= cursor)
                continue;

            if (booking.StartAtUtc >= end)
                break;

            if (booking.StartAtUtc > cursor)
            {
                var freeEnd = booking.StartAtUtc < end
                    ? booking.StartAtUtc
                    : end;

                if ((freeEnd - cursor).TotalMinutes >= 15)
                {
                    freeWindows.Add((
                        window.Id,
                        cursor,
                        freeEnd));
                }
            }

            if (booking.EndAtUtc > cursor)
                cursor = booking.EndAtUtc;

            if (cursor >= end)
                break;
        }

        if ((end - cursor).TotalMinutes >= 15)
        {
            freeWindows.Add((
                window.Id,
                cursor,
                end));
        }
    }

    var items = freeWindows
        .OrderBy(x => x.StartAtUtc)
        .ThenBy(x => x.Id)
        .Take(500)
        .Select(x => new
        {
            x.Id,
            x.StartAtUtc,
            x.EndAtUtc
        })
        .ToList();

    return Results.Ok(items);
});


// MY PET SITTER AVAILABILITY
app.MapGet("/pet-sitters/availability/mine", async (
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var now = DateTime.UtcNow;

    var items = await db.PetSitterAvailabilities
        .AsNoTracking()
        .Where(x =>
            x.EndAtUtc > now &&
            db.PetSitters.Any(s =>
                s.Id == x.PetSitterId &&
                s.OwnerUserId == userId.Value))
        .OrderBy(x => x.StartAtUtc)
        .Take(500)
        .ToListAsync();

    return Results.Ok(items);
}).RequireAuthorization();

// CREATE PET SITTER AVAILABILITY
app.MapPost("/pet-sitters/availability", async (
    LoyalAnimal.Shared.PetSitterAvailability input,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var now = DateTime.UtcNow;
    var start = input.StartAtUtc;
    var end = input.EndAtUtc;

    if (start.Kind != DateTimeKind.Utc ||
        end.Kind != DateTimeKind.Utc ||
        start <= now ||
        end <= start ||
        end > now.AddDays(90) ||
        end - start < TimeSpan.FromMinutes(15) ||
        end - start > TimeSpan.FromDays(7))
    {
        return Results.BadRequest(new
        {
            message = "Gecersiz UTC tarih veya saat araligi."
        });
    }

    try
    {
        await using var transaction =
            await db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);

        var sitter = await db.PetSitters
            .FirstOrDefaultAsync(x =>
                x.OwnerUserId == userId.Value &&
                x.IsApproved &&
                x.IsActive);

        if (sitter == null)
            return Results.Forbid();

        var overlaps =
            await db.PetSitterAvailabilities.AnyAsync(x =>
                x.PetSitterId == sitter.Id &&
                x.StartAtUtc < end &&
                x.EndAtUtc > start);

        if (overlaps)
            return Results.Conflict(new
            {
                message = "Takvim kayitlari cakisiyor."
            });

        var bookingOverlap =
            await db.PetSitterBookings.AnyAsync(x =>
                x.PetSitterId == sitter.Id &&
                x.StartAtUtc < end &&
                x.EndAtUtc > start &&
                x.Status != "Cancelled" &&
                x.Status != "Rejected");

        if (bookingOverlap)
            return Results.Conflict(new
            {
                message = "Bu aralikta rezervasyon bulunuyor."
            });

        var availability =
            new LoyalAnimal.Shared.PetSitterAvailability
            {
                PetSitterId = sitter.Id,
                StartAtUtc = start,
                EndAtUtc = end,
                IsAvailable = true
            };

        db.PetSitterAvailabilities.Add(availability);

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return Results.Created(
            "/pet-sitters/availability/mine",
            availability);
    }
    catch (Npgsql.PostgresException ex)
        when (ex.SqlState == "40001" ||
              ex.SqlState == "40P01")
    {
        return Results.Conflict(new
        {
            message = "Takvim degisti. Tekrar deneyiniz."
        });
    }
    catch (Microsoft.EntityFrameworkCore.DbUpdateException ex)
        when (
            ex.InnerException is Npgsql.PostgresException pg
                && (pg.SqlState == "23505" ||
                    pg.SqlState == "40001" ||
                    pg.SqlState == "40P01")
            ||
            ex.InnerException is Microsoft.Data.Sqlite.SqliteException sq
                && (sq.SqliteErrorCode == 5 ||
                    sq.SqliteErrorCode == 6 ||
                    sq.SqliteExtendedErrorCode == 2067))
    {
        return Results.Conflict(new
        {
            message = "Takvim degisti. Tekrar deneyiniz."
        });
    }
    catch (Microsoft.Data.Sqlite.SqliteException ex)
        when (ex.SqliteErrorCode == 5 ||
              ex.SqliteErrorCode == 6)
    {
        return Results.Conflict(new
        {
            message = "Takvim mesgul. Tekrar deneyiniz."
        });
    }
}).RequireAuthorization();

// DELETE PET SITTER AVAILABILITY
app.MapDelete(
    "/pet-sitters/availability/{availabilityId:int}",
    async (
        int availabilityId,
        AppDbContext db,
        System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    try
    {
        await using var transaction =
            await db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);

        var item = await db.PetSitterAvailabilities
            .FirstOrDefaultAsync(x =>
                x.Id == availabilityId &&
                db.PetSitters.Any(s =>
                    s.Id == x.PetSitterId &&
                    s.OwnerUserId == userId.Value));

        if (item == null)
            return Results.NotFound();

        var hasBooking =
            await db.PetSitterBookings.AnyAsync(x =>
                x.PetSitterId == item.PetSitterId &&
                x.StartAtUtc < item.EndAtUtc &&
                x.EndAtUtc > item.StartAtUtc &&
                x.Status != "Cancelled" &&
                x.Status != "Rejected");

        if (hasBooking)
            return Results.Conflict(new
            {
                message = "Rezervasyon bulunan takvim silinemez."
            });

        db.PetSitterAvailabilities.Remove(item);

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return Results.Ok(new
        {
            success = true,
            availabilityId
        });
    }
    catch (Npgsql.PostgresException ex)
        when (ex.SqlState == "40001" ||
              ex.SqlState == "40P01")
    {
        return Results.Conflict();
    }
    catch (Microsoft.EntityFrameworkCore.DbUpdateException ex)
        when (
            ex.InnerException is Npgsql.PostgresException pg
                && (pg.SqlState == "40001" ||
                    pg.SqlState == "40P01")
            ||
            ex.InnerException is Microsoft.Data.Sqlite.SqliteException sq
                && (sq.SqliteErrorCode == 5 ||
                    sq.SqliteErrorCode == 6))
    {
        return Results.Conflict();
    }
    catch (Microsoft.Data.Sqlite.SqliteException ex)
        when (ex.SqliteErrorCode == 5 ||
              ex.SqliteErrorCode == 6)
    {
        return Results.Conflict();
    }
}).RequireAuthorization();


// CREATE PET SITTER BOOKING
app.MapPost("/pet-sitters/bookings", async (
    LoyalAnimal.Shared.PetSitterBooking input,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var now = DateTime.UtcNow;
    var start = input.StartAtUtc;
    var notes = input.Notes?.Trim() ?? "";

    if (input.PetId <= 0 ||
        input.PetSitterId <= 0 ||
        input.ServiceId <= 0 ||
        start.Kind != DateTimeKind.Utc ||
        start <= now ||
        start >= now.AddDays(90) ||
        notes.Length > 2000)
    {
        return Results.BadRequest(new
        {
            message = "Gecersiz rezervasyon bilgileri."
        });
    }

    try
    {
        await using var transaction =
            await db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);

        var pet = await db.Pets
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.Id == input.PetId &&
                x.OwnerUserId == userId.Value);

        if (pet == null)
            return Results.NotFound(new
            {
                message = "Evcil hayvan bulunamadi."
            });

        var sitter = await db.PetSitters
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.Id == input.PetSitterId &&
                x.IsApproved &&
                x.IsActive);

        if (sitter == null)
            return Results.NotFound();

        if (sitter.OwnerUserId == userId.Value)
            return Results.BadRequest(new
            {
                message = "Kendinize rezervasyon yapamazsiniz."
            });

        var blocked = await db.UserBlocks.AnyAsync(x =>
            (x.BlockerUserId == userId.Value &&
             x.BlockedUserId == sitter.OwnerUserId) ||
            (x.BlockerUserId == sitter.OwnerUserId &&
             x.BlockedUserId == userId.Value));

        if (blocked)
            return Results.Forbid();

        var service = await db.PetSitterServices
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.Id == input.ServiceId &&
                x.PetSitterId == sitter.Id &&
                x.IsActive);

        if (service == null)
            return Results.NotFound();

        if (service.DurationMinutes < 15 ||
            service.DurationMinutes > 10080 ||
            service.Price < 1m ||
            service.Price > 1000000m ||
            decimal.Round(service.Price, 2) != service.Price ||
            service.Currency != "TRY")
        {
            return Results.Conflict(new
            {
                message = "Hizmet bilgileri gecersiz."
            });
        }

        var end = start.AddMinutes(
            service.DurationMinutes);

        if (end > now.AddDays(90))
            return Results.BadRequest();

        var available =
            await db.PetSitterAvailabilities.AnyAsync(x =>
                x.PetSitterId == sitter.Id &&
                x.IsAvailable &&
                x.StartAtUtc <= start &&
                x.EndAtUtc >= end);

        if (!available)
            return Results.Conflict(new
            {
                message = "Bakici bu saatlerde musait degil."
            });

        var sitterOverlap =
            await db.PetSitterBookings.AnyAsync(x =>
                x.PetSitterId == sitter.Id &&
                x.StartAtUtc < end &&
                x.EndAtUtc > start &&
                x.Status != "Cancelled" &&
                x.Status != "Rejected");

        if (sitterOverlap)
            return Results.Conflict(new
            {
                message = "Bu saatlerde rezervasyon bulunuyor."
            });

        var petOverlap =
            await db.PetSitterBookings.AnyAsync(x =>
                x.PetId == pet.Id &&
                x.StartAtUtc < end &&
                x.EndAtUtc > start &&
                x.Status != "Cancelled" &&
                x.Status != "Rejected");

        if (petOverlap)
            return Results.Conflict(new
            {
                message = "Hayvanin mevcut rezervasyonu bulunuyor."
            });

        var booking =
            new LoyalAnimal.Shared.PetSitterBooking
            {
                PetSitterId = sitter.Id,
                ServiceId = service.Id,
                UserId = userId.Value,
                PetId = pet.Id,
                StartAtUtc = start,
                EndAtUtc = end,
                TotalPrice = service.Price,
                Currency = service.Currency,
                Notes = notes,
                Status = "Pending",
                PaymentStatus = "Unpaid",
                CreatedAtUtc = DateTime.UtcNow
            };

        db.PetSitterBookings.Add(booking);

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return Results.Created(
            $"/pet-sitters/bookings/{booking.Id}",
            booking);
    }
    catch (Npgsql.PostgresException ex)
        when (ex.SqlState == "40001" ||
              ex.SqlState == "40P01")
    {
        return Results.Conflict(new
        {
            message = "Takvim degisti. Tekrar deneyiniz."
        });
    }
    catch (Microsoft.EntityFrameworkCore.DbUpdateException ex)
        when (
            ex.InnerException is Npgsql.PostgresException pg
                && (pg.SqlState == "40001" ||
                    pg.SqlState == "40P01" ||
                    pg.SqlState == "23505")
            ||
            ex.InnerException is Microsoft.Data.Sqlite.SqliteException sq
                && (sq.SqliteErrorCode == 5 ||
                    sq.SqliteErrorCode == 6))
    {
        return Results.Conflict(new
        {
            message = "Rezervasyon cakismasi. Tekrar deneyiniz."
        });
    }
    catch (Microsoft.Data.Sqlite.SqliteException ex)
        when (ex.SqliteErrorCode == 5 ||
              ex.SqliteErrorCode == 6)
    {
        return Results.Conflict(new
        {
            message = "Takvim mesgul. Tekrar deneyiniz."
        });
    }
}).RequireAuthorization();

// MY PET SITTER BOOKINGS
app.MapGet("/pet-sitters/bookings/mine", async (
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal,
    int? page,
    int? pageSize) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var currentPage = page ?? 1;
    var size = pageSize ?? 20;

    if (currentPage < 1 || currentPage > 10000 ||
        size < 1 || size > 100)
        return Results.BadRequest();

    var query = db.PetSitterBookings
        .AsNoTracking()
        .Where(x => x.UserId == userId.Value);

    var total = await query.CountAsync();

    var items = await query
        .OrderByDescending(x => x.CreatedAtUtc)
        .ThenByDescending(x => x.Id)
        .Skip((currentPage - 1) * size)
        .Take(size)
        .ToListAsync();

    return Results.Ok(new
    {
        items,
        total,
        page = currentPage,
        pageSize = size
    });
}).RequireAuthorization();

// RECEIVED PET SITTER BOOKINGS
app.MapGet("/pet-sitters/bookings/received", async (
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal,
    int? page,
    int? pageSize) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var currentPage = page ?? 1;
    var size = pageSize ?? 20;

    if (currentPage < 1 || currentPage > 10000 ||
        size < 1 || size > 100)
        return Results.BadRequest();

    var query = db.PetSitterBookings
        .AsNoTracking()
        .Where(x => db.PetSitters.Any(s =>
            s.Id == x.PetSitterId &&
            s.OwnerUserId == userId.Value));

    var total = await query.CountAsync();

    var items = await query
        .OrderByDescending(x => x.CreatedAtUtc)
        .ThenByDescending(x => x.Id)
        .Skip((currentPage - 1) * size)
        .Take(size)
        .ToListAsync();

    return Results.Ok(new
    {
        items,
        total,
        page = currentPage,
        pageSize = size
    });
}).RequireAuthorization();

// PET SITTER BOOKING DETAILS
app.MapGet("/pet-sitters/bookings/{bookingId:int}", async (
    int bookingId,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var booking = await db.PetSitterBookings
        .AsNoTracking()
        .FirstOrDefaultAsync(x =>
            x.Id == bookingId &&
            (x.UserId == userId.Value ||
             db.PetSitters.Any(s =>
                 s.Id == x.PetSitterId &&
                 s.OwnerUserId == userId.Value)));

    if (booking == null)
        return Results.NotFound();

    return Results.Ok(booking);
}).RequireAuthorization();


// PET SITTER BOOKING STATUS TRANSITION
async Task<IResult> ChangePetSitterBookingStatusAsync(
    int bookingId,
    string action,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal)
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    try
    {
        await using var transaction =
            await db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);

        var booking = await db.PetSitterBookings
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.Id == bookingId);

        if (booking == null)
            return Results.NotFound();

        var sitter = await db.PetSitters
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.Id == booking.PetSitterId);

        if (sitter == null)
            return Results.NotFound();

        var isCustomer =
            booking.UserId == userId.Value;

        var isSitter =
            sitter.OwnerUserId == userId.Value;

        if (!isCustomer && !isSitter)
            return Results.NotFound();


        // PAYTR BOOKING PAYMENT GUARD

        if (await db.PaymentTransactions.AnyAsync(p =>
            p.Purpose == "PetSitterBooking" &&
            p.ReferenceId == booking.Id &&
            !p.IsTestMode &&
            p.Status != "Failed"))
        {
            return Results.Conflict(new
            {
                message = "Odeme islemi devam ediyor."
            });
        }

        if (booking.PaymentStatus != "Unpaid")
        {
            return Results.Conflict(new
            {
                message = "Odeme islemi bulunan rezervasyon degistirilemez."
            });
        }

        var now = DateTime.UtcNow;
        string nextStatus;

        switch (action)
        {
            case "approve":

                if (!isSitter)
                    return Results.Forbid();

                if (!sitter.IsApproved ||
                    !sitter.IsActive ||
                    booking.Status != "Pending" ||
                    booking.StartAtUtc <= now)
                {
                    return Results.Conflict(new
                    {
                        message = "Rezervasyon onaylanabilir durumda degil."
                    });
                }

                var blocked = await db.UserBlocks
                    .AnyAsync(x =>
                        (x.BlockerUserId == booking.UserId &&
                         x.BlockedUserId == sitter.OwnerUserId) ||
                        (x.BlockerUserId == sitter.OwnerUserId &&
                         x.BlockedUserId == booking.UserId));

                if (blocked)
                    return Results.Forbid();

                var petExists = await db.Pets
                    .AnyAsync(x =>
                        x.Id == booking.PetId &&
                        x.OwnerUserId == booking.UserId);

                if (!petExists)
                    return Results.Conflict();

                var available =
                    await db.PetSitterAvailabilities.AnyAsync(x =>
                        x.PetSitterId == sitter.Id &&
                        x.IsAvailable &&
                        x.StartAtUtc <= booking.StartAtUtc &&
                        x.EndAtUtc >= booking.EndAtUtc);

                if (!available)
                    return Results.Conflict();

                var overlap =
                    await db.PetSitterBookings.AnyAsync(x =>
                        x.Id != booking.Id &&
                        (x.PetSitterId == booking.PetSitterId ||
                         x.PetId == booking.PetId) &&
                        x.StartAtUtc < booking.EndAtUtc &&
                        x.EndAtUtc > booking.StartAtUtc &&
                        x.Status != "Cancelled" &&
                        x.Status != "Rejected");

                if (overlap)
                    return Results.Conflict();

                nextStatus = "Approved";
                break;

            case "reject":

                if (!isSitter)
                    return Results.Forbid();

                if (booking.Status != "Pending")
                    return Results.Conflict();

                nextStatus = "Rejected";
                break;

            case "cancel":

                if (booking.Status != "Pending" &&
                    booking.Status != "Approved")
                    return Results.Conflict();

                if (booking.Status == "Approved" &&
                    booking.StartAtUtc <= now)
                {
                    return Results.Conflict(new
                    {
                        message = "Baslamis rezervasyon iptal edilemez."
                    });
                }

                nextStatus = "Cancelled";
                break;

            default:
                return Results.BadRequest();
        }

        var previousStatus = booking.Status;

        var updated = await db.PetSitterBookings
            .Where(x =>
                x.Id == bookingId &&
                x.Status == previousStatus &&
                x.PaymentStatus == "Unpaid")
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.Status, nextStatus));

        if (updated != 1)
        {
            return Results.Conflict(new
            {
                message = "Rezervasyon durumu degisti."
            });
        }

        await transaction.CommitAsync();

        return Results.Ok(new
        {
            success = true,
            bookingId,
            previousStatus,
            status = nextStatus,
            paymentStatus = "Unpaid"
        });
    }
    catch (Npgsql.PostgresException ex)
        when (ex.SqlState == "40001" ||
              ex.SqlState == "40P01")
    {
        return Results.Conflict(new
        {
            message = "Rezervasyon degisti. Tekrar deneyiniz."
        });
    }
    catch (Microsoft.EntityFrameworkCore.DbUpdateException ex)
        when (
            ex.InnerException is Npgsql.PostgresException pg
                && (pg.SqlState == "40001" ||
                    pg.SqlState == "40P01")
            ||
            ex.InnerException is Microsoft.Data.Sqlite.SqliteException sq
                && (sq.SqliteErrorCode == 5 ||
                    sq.SqliteErrorCode == 6))
    {
        return Results.Conflict();
    }
    catch (Microsoft.Data.Sqlite.SqliteException ex)
        when (ex.SqliteErrorCode == 5 ||
              ex.SqliteErrorCode == 6)
    {
        return Results.Conflict();
    }
}

// APPROVE PET SITTER BOOKING
app.MapPost(
    "/pet-sitters/bookings/{bookingId:int}/approve",
    async (
        int bookingId,
        AppDbContext db,
        System.Security.Claims.ClaimsPrincipal principal) =>
{
    return await ChangePetSitterBookingStatusAsync(
        bookingId, "approve", db, principal);
}).RequireAuthorization();

// REJECT PET SITTER BOOKING
app.MapPost(
    "/pet-sitters/bookings/{bookingId:int}/reject",
    async (
        int bookingId,
        AppDbContext db,
        System.Security.Claims.ClaimsPrincipal principal) =>
{
    return await ChangePetSitterBookingStatusAsync(
        bookingId, "reject", db, principal);
}).RequireAuthorization();

// CANCEL PET SITTER BOOKING
app.MapPost(
    "/pet-sitters/bookings/{bookingId:int}/cancel",
    async (
        int bookingId,
        AppDbContext db,
        System.Security.Claims.ClaimsPrincipal principal) =>
{
    return await ChangePetSitterBookingStatusAsync(
        bookingId, "cancel", db, principal);
}).RequireAuthorization();


// PET WALK DATABASE CONFLICT CONTROL
bool IsPetWalkDatabaseConflict(Exception ex)
{
    var cause = ex is
        Microsoft.EntityFrameworkCore.DbUpdateException
        ? ex.InnerException
        : ex;

    return
        cause is Npgsql.PostgresException pg &&
        (pg.SqlState == "40001" ||
         pg.SqlState == "40P01" ||
         pg.SqlState == "23505")
        ||
        cause is Microsoft.Data.Sqlite.SqliteException sq &&
        (sq.SqliteErrorCode == 5 ||
         sq.SqliteErrorCode == 6 ||
         sq.SqliteExtendedErrorCode == 2067);
}

// START PET WALK
app.MapPost("/pet-walks/{bookingId:int}/start", async (
    int bookingId,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    try
    {
        await using var transaction =
            await db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);

        var booking = await db.PetSitterBookings
            .FirstOrDefaultAsync(x =>
                x.Id == bookingId &&
                db.PetSitters.Any(s =>
                    s.Id == x.PetSitterId &&
                    s.OwnerUserId == userId.Value &&
                    s.IsApproved &&
                    s.IsActive));

        if (booking == null)
            return Results.NotFound();

        if (booking.Status != "Approved")
            return Results.Conflict(new
            {
                message = "Rezervasyon onaylanmis olmali."
            });

        if (booking.PaymentStatus != "Paid")
            return Results.Conflict(new
            {
                message = "Dogrulanmis odeme gerekli."
            });

        var now = DateTime.UtcNow;

        if (now < booking.StartAtUtc ||
            now >= booking.EndAtUtc)
        {
            return Results.Conflict(new
            {
                message = "Yuruyus rezervasyon saatinde baslatilabilir."
            });
        }

        var isWalkingService =
            await db.PetSitterServices.AnyAsync(x =>
                x.Id == booking.ServiceId &&
                x.PetSitterId == booking.PetSitterId &&
                x.ServiceType == "DogWalking");

        if (!isWalkingService)
            return Results.BadRequest();

        var petExists = await db.Pets.AnyAsync(x =>
            x.Id == booking.PetId &&
            x.OwnerUserId == booking.UserId);

        if (!petExists)
            return Results.Conflict();

        var blocked = await db.UserBlocks.AnyAsync(x =>
            (x.BlockerUserId == userId.Value &&
             x.BlockedUserId == booking.UserId) ||
            (x.BlockerUserId == booking.UserId &&
             x.BlockedUserId == userId.Value));

        if (blocked)
            return Results.Forbid();

        var existing = await db.PetWalkSessions
            .AnyAsync(x => x.BookingId == bookingId);

        if (existing)
            return Results.Conflict(new
            {
                message = "Yuruyus oturumu zaten mevcut."
            });


        var activeBooking =
            await db.PetSitterBookings.AnyAsync(x =>
                x.Id != bookingId &&
                x.Status == "InProgress" &&
                (x.PetSitterId == booking.PetSitterId ||
                 x.PetId == booking.PetId));

        if (activeBooking)
            return Results.Conflict(new
            {
                message = "Devam eden bakim rezervasyonu bulunuyor."
            });

        var activeWalk = await db.PetWalkSessions
            .AnyAsync(x =>
                (x.PetSitterId == booking.PetSitterId ||
                 x.PetId == booking.PetId) &&
                x.Status == "InProgress");

        if (activeWalk)
            return Results.Conflict(new
            {
                message = "Aktif yuruyus oturumu bulunuyor."
            });

        var session = new LoyalAnimal.Shared.PetWalkSession
        {
            BookingId = booking.Id,
            PetSitterId = booking.PetSitterId,
            PetId = booking.PetId,
            StartedAtUtc = now,
            EndedAtUtc = null,
            DistanceMeters = 0,
            Status = "InProgress",
            CreatedAtUtc = now
        };

        booking.Status = "InProgress";

        db.PetWalkSessions.Add(session);

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return Results.Ok(session);
    }
    catch (Exception ex)
        when (IsPetWalkDatabaseConflict(ex))
    {
        return Results.Conflict(new
        {
            message = "Yuruyus durumu degisti. Tekrar deneyiniz."
        });
    }
}).RequireAuthorization();

// FINISH PET WALK
app.MapPost("/pet-walks/{walkId:int}/finish", async (
    int walkId,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    try
    {
        await using var transaction =
            await db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);

        var session = await db.PetWalkSessions
            .FirstOrDefaultAsync(x =>
                x.Id == walkId &&
                db.PetSitters.Any(s =>
                    s.Id == x.PetSitterId &&
                    s.OwnerUserId == userId.Value));

        if (session == null)
            return Results.NotFound();

        if (session.Status != "InProgress" ||
            !session.StartedAtUtc.HasValue ||
            session.EndedAtUtc.HasValue)
            return Results.Conflict();

        var booking = await db.PetSitterBookings
            .FirstOrDefaultAsync(x =>
                x.Id == session.BookingId &&
                x.PetSitterId == session.PetSitterId &&
                x.PetId == session.PetId);

        if (booking == null ||
            booking.Status != "InProgress")
            return Results.Conflict();

        var now = DateTime.UtcNow;

        if (now < session.StartedAtUtc.Value)
            return Results.Conflict();

        session.EndedAtUtc = now;
        session.Status = "Completed";

        booking.Status = "Completed";

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return Results.Ok(new
        {
            success = true,
            walkId,
            session.Status,
            session.StartedAtUtc,
            session.EndedAtUtc,
            session.DistanceMeters,
            durationSeconds =
                (now - session.StartedAtUtc.Value)
                    .TotalSeconds
        });
    }
    catch (Exception ex)
        when (IsPetWalkDatabaseConflict(ex))
    {
        return Results.Conflict();
    }
}).RequireAuthorization();

// PET WALK SESSION DETAILS
app.MapGet("/pet-walks/{walkId:int}", async (
    int walkId,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var session = await db.PetWalkSessions
        .AsNoTracking()
        .FirstOrDefaultAsync(x =>
            x.Id == walkId &&
            db.PetSitterBookings.Any(b =>
                b.Id == x.BookingId &&
                (b.UserId == userId.Value ||
                 db.PetSitters.Any(s =>
                     s.Id == b.PetSitterId &&
                     s.OwnerUserId == userId.Value))));

    if (session == null)
        return Results.NotFound();

    return Results.Ok(session);
}).RequireAuthorization();

// PET WALK SESSION BY BOOKING
app.MapGet("/pet-walks/booking/{bookingId:int}", async (
    int bookingId,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var session = await db.PetWalkSessions
        .AsNoTracking()
        .FirstOrDefaultAsync(x =>
            x.BookingId == bookingId &&
            db.PetSitterBookings.Any(b =>
                b.Id == bookingId &&
                (b.UserId == userId.Value ||
                 db.PetSitters.Any(s =>
                     s.Id == b.PetSitterId &&
                     s.OwnerUserId == userId.Value))));

    if (session == null)
        return Results.NotFound();

    return Results.Ok(session);
}).RequireAuthorization();


// PET WALK DISTANCE CALCULATION
double CalculatePetWalkDistance(
    double lat1,
    double lon1,
    double lat2,
    double lon2)
{
    const double radius = 6371000;

    double Rad(double value)
        => value * Math.PI / 180.0;

    var dLat = Rad(lat2 - lat1);
    var dLon = Rad(lon2 - lon1);

    var a =
        Math.Pow(Math.Sin(dLat / 2), 2) +
        Math.Cos(Rad(lat1)) *
        Math.Cos(Rad(lat2)) *
        Math.Pow(Math.Sin(dLon / 2), 2);

    a = Math.Clamp(a, 0.0, 1.0);

    return radius * 2 *
        Math.Atan2(
            Math.Sqrt(a),
            Math.Sqrt(1 - a));
}

// RECORD PET WALK GPS LOCATION
app.MapPost("/pet-walks/{walkId:int}/locations", async (
    int walkId,
    LoyalAnimal.Shared.PetWalkLocation input,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    if (!double.IsFinite(input.Latitude) ||
        !double.IsFinite(input.Longitude) ||
        input.Latitude < -90 ||
        input.Latitude > 90 ||
        input.Longitude < -180 ||
        input.Longitude > 180 ||
        !input.AccuracyMeters.HasValue ||
        !double.IsFinite(input.AccuracyMeters.Value) ||
        input.AccuracyMeters.Value <= 0 ||
        input.AccuracyMeters.Value > 50 ||
        input.RecordedAtUtc.Kind != DateTimeKind.Utc)
    {
        return Results.BadRequest(new
        {
            message = "Gecersiz GPS bilgileri."
        });
    }

    var now = DateTime.UtcNow;

    if (input.RecordedAtUtc > now ||
        input.RecordedAtUtc < now.AddMinutes(-2))
        return Results.BadRequest(new
        {
            message = "GPS zaman bilgisi gecersiz."
        });

    try
    {
        await using var transaction =
            await db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);

        var session = await db.PetWalkSessions
            .FirstOrDefaultAsync(x =>
                x.Id == walkId &&
                db.PetSitters.Any(s =>
                    s.Id == x.PetSitterId &&
                    s.OwnerUserId == userId.Value &&
                    s.IsApproved &&
                    s.IsActive));

        if (session == null)
            return Results.NotFound();

        if (session.Status != "InProgress" ||
            !session.StartedAtUtc.HasValue ||
            session.EndedAtUtc.HasValue)
            return Results.Conflict();

        if (input.RecordedAtUtc <
            session.StartedAtUtc.Value)
            return Results.BadRequest();

        var booking = await db.PetSitterBookings
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.Id == session.BookingId &&
                x.PetSitterId == session.PetSitterId &&
                x.PetId == session.PetId &&
                x.Status == "InProgress" &&
                x.PaymentStatus == "Paid");

        if (booking == null)
            return Results.Conflict();

        if (now >= booking.EndAtUtc)
            return Results.Conflict(new
            {
                message = "Konum kayit suresi sona erdi."
            });

        var blocked = await db.UserBlocks.AnyAsync(x =>
            (x.BlockerUserId == userId.Value &&
             x.BlockedUserId == booking.UserId) ||
            (x.BlockerUserId == booking.UserId &&
             x.BlockedUserId == userId.Value));

        if (blocked)
            return Results.Forbid();

        var previous = await db.PetWalkLocations
            .AsNoTracking()
            .Where(x => x.WalkSessionId == walkId)
            .OrderByDescending(x => x.RecordedAtUtc)
            .ThenByDescending(x => x.Id)
            .FirstOrDefaultAsync();

        double distance = 0;
        double? speed = null;

        if (previous != null)
        {
            var seconds =
                (input.RecordedAtUtc -
                 previous.RecordedAtUtc).TotalSeconds;

            if (seconds < 5 ||
                (now - previous.ReceivedAtUtc)
                    .TotalSeconds < 5)
            {
                return Results.Conflict(new
                {
                    message = "GPS kayitlari cok sik gonderiliyor."
                });
            }

            distance = CalculatePetWalkDistance(
                previous.Latitude,
                previous.Longitude,
                input.Latitude,
                input.Longitude);

            speed = distance / seconds;

            if (speed > 12)
            {
                return Results.BadRequest(new
                {
                    message = "Olagandisi GPS hareketi."
                });
            }

            var noiseThreshold = Math.Max(
                5.0,
                Math.Max(
                    previous.AccuracyMeters ?? 0,
                    input.AccuracyMeters.Value));

            if (distance < noiseThreshold)
                distance = 0;
        }

        var location =
            new LoyalAnimal.Shared.PetWalkLocation
            {
                WalkSessionId = session.Id,
                Latitude = input.Latitude,
                Longitude = input.Longitude,
                AccuracyMeters = input.AccuracyMeters,
                SpeedMetersPerSecond = speed,
                RecordedAtUtc = input.RecordedAtUtc,
                ReceivedAtUtc = now
            };

        db.PetWalkLocations.Add(location);

        session.DistanceMeters += distance;

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return Results.Ok(new
        {
            success = true,
            location.Id,
            walkId,
            addedDistanceMeters = distance,
            totalDistanceMeters = session.DistanceMeters,
            location.RecordedAtUtc
        });
    }
    catch (Exception ex)
        when (IsPetWalkDatabaseConflict(ex))
    {
        return Results.Conflict(new
        {
            message = "GPS kaydi degisti. Tekrar deneyiniz."
        });
    }
}).RequireAuthorization();

// PET WALK GPS ROUTE
app.MapGet("/pet-walks/{walkId:int}/locations", async (
    int walkId,
    int? afterId,
    int? limit,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var size = limit ?? 500;
    var cursor = afterId ?? 0;

    if (size < 1 || size > 1000 || cursor < 0)
        return Results.BadRequest();

    var session = await db.PetWalkSessions
        .AsNoTracking()
        .FirstOrDefaultAsync(x => x.Id == walkId);

    if (session == null)
        return Results.NotFound();

    var booking = await db.PetSitterBookings
        .AsNoTracking()
        .FirstOrDefaultAsync(x =>
            x.Id == session.BookingId);

    if (booking == null)
        return Results.NotFound();

    var sitter = await db.PetSitters
        .AsNoTracking()
        .FirstOrDefaultAsync(x =>
            x.Id == session.PetSitterId);

    if (sitter == null)
        return Results.NotFound();

    if (booking.UserId != userId.Value &&
        sitter.OwnerUserId != userId.Value)
        return Results.NotFound();

    var blocked = await db.UserBlocks.AnyAsync(x =>
        (x.BlockerUserId == booking.UserId &&
         x.BlockedUserId == sitter.OwnerUserId) ||
        (x.BlockerUserId == sitter.OwnerUserId &&
         x.BlockedUserId == booking.UserId));

    if (blocked)
        return Results.Forbid();

    var items = await db.PetWalkLocations
        .AsNoTracking()
        .Where(x =>
            x.WalkSessionId == walkId &&
            x.Id > cursor)
        .OrderBy(x => x.Id)
        .Take(size + 1)
        .Select(x => new
        {
            x.Id,
            x.Latitude,
            x.Longitude,
            x.AccuracyMeters,
            x.SpeedMetersPerSecond,
            x.RecordedAtUtc
        })
        .ToListAsync();

    var hasMore = items.Count > size;

    if (hasMore)
        items.RemoveAt(items.Count - 1);

    return Results.Ok(new
    {
        walkId,
        session.Status,
        session.DistanceMeters,
        items,
        hasMore,
        nextAfterId = items.Count == 0
            ? cursor
            : items[items.Count - 1].Id
    });
}).RequireAuthorization();


// CREATE PET WALK EVENT
app.MapPost("/pet-walks/{walkId:int}/events", async (
    int walkId,
    LoyalAnimal.Shared.PetWalkEvent input,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var eventType = input.EventType?.Trim() ?? "";
    var notes = input.Notes?.Trim() ?? "";

    var allowedTypes = new[]
    {
        "Food",
        "Water",
        "Urination",
        "Defecation",
        "Rest",
        "Play",
        "Medication",
        "Other"
    };

    if (!allowedTypes.Contains(eventType) ||
        notes.Length > 2000)
        return Results.BadRequest();

    if (input.Latitude.HasValue !=
        input.Longitude.HasValue)
        return Results.BadRequest();

    if (input.Latitude.HasValue &&
        (!double.IsFinite(input.Latitude.Value) ||
         !double.IsFinite(input.Longitude!.Value) ||
         input.Latitude.Value < -90 ||
         input.Latitude.Value > 90 ||
         input.Longitude.Value < -180 ||
         input.Longitude.Value > 180))
        return Results.BadRequest();

    try
    {
        await using var transaction =
            await db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);

        var session = await db.PetWalkSessions
            .FirstOrDefaultAsync(x =>
                x.Id == walkId &&
                db.PetSitters.Any(s =>
                    s.Id == x.PetSitterId &&
                    s.OwnerUserId == userId.Value &&
                    s.IsApproved &&
                    s.IsActive));

        if (session == null)
            return Results.NotFound();

        if (session.Status != "InProgress" ||
            !session.StartedAtUtc.HasValue ||
            session.EndedAtUtc.HasValue)
            return Results.Conflict();

        var booking = await db.PetSitterBookings
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.Id == session.BookingId &&
                x.PetSitterId == session.PetSitterId &&
                x.PetId == session.PetId &&
                x.Status == "InProgress" &&
                x.PaymentStatus == "Paid");

        if (booking == null)
            return Results.Conflict();

        var now = DateTime.UtcNow;

        if (now >= booking.EndAtUtc)
            return Results.Conflict();

        var blocked = await db.UserBlocks.AnyAsync(x =>
            (x.BlockerUserId == userId.Value &&
             x.BlockedUserId == booking.UserId) ||
            (x.BlockerUserId == booking.UserId &&
             x.BlockedUserId == userId.Value));

        if (blocked)
            return Results.Forbid();

        var cutoff = now.AddSeconds(-5);

        var recent = await db.PetWalkEvents.AnyAsync(x =>
            x.WalkSessionId == walkId &&
            x.CreatedAtUtc > cutoff);

        if (recent)
            return Results.Conflict(new
            {
                message = "Etkinlikler cok sik gonderiliyor."
            });

        var item = new LoyalAnimal.Shared.PetWalkEvent
        {
            WalkSessionId = session.Id,
            EventType = eventType,
            Notes = notes,
            Latitude = input.Latitude,
            Longitude = input.Longitude,
            CreatedAtUtc = now
        };

        db.PetWalkEvents.Add(item);

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return Results.Ok(item);
    }
    catch (Exception ex)
        when (IsPetWalkDatabaseConflict(ex))
    {
        return Results.Conflict();
    }
}).RequireAuthorization();

// LIST PET WALK EVENTS
app.MapGet("/pet-walks/{walkId:int}/events", async (
    int walkId,
    int? afterId,
    int? limit,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var cursor = afterId ?? 0;
    var size = limit ?? 100;

    if (cursor < 0 || size < 1 || size > 500)
        return Results.BadRequest();

    var session = await db.PetWalkSessions
        .AsNoTracking()
        .FirstOrDefaultAsync(x => x.Id == walkId);

    if (session == null)
        return Results.NotFound();

    var booking = await db.PetSitterBookings
        .AsNoTracking()
        .FirstOrDefaultAsync(x =>
            x.Id == session.BookingId);

    var sitter = await db.PetSitters
        .AsNoTracking()
        .FirstOrDefaultAsync(x =>
            x.Id == session.PetSitterId);

    if (booking == null || sitter == null)
        return Results.NotFound();

    if (booking.UserId != userId.Value &&
        sitter.OwnerUserId != userId.Value)
        return Results.NotFound();

    var blocked = await db.UserBlocks.AnyAsync(x =>
        (x.BlockerUserId == booking.UserId &&
         x.BlockedUserId == sitter.OwnerUserId) ||
        (x.BlockerUserId == sitter.OwnerUserId &&
         x.BlockedUserId == booking.UserId));

    if (blocked)
        return Results.Forbid();

    var items = await db.PetWalkEvents
        .AsNoTracking()
        .Where(x =>
            x.WalkSessionId == walkId &&
            x.Id > cursor)
        .OrderBy(x => x.Id)
        .Take(size + 1)
        .ToListAsync();

    var hasMore = items.Count > size;

    if (hasMore)
        items.RemoveAt(items.Count - 1);

    return Results.Ok(new
    {
        walkId,
        items,
        hasMore,
        nextAfterId = items.Count == 0
            ? cursor
            : items[items.Count - 1].Id
    });
}).RequireAuthorization();


// UPLOAD PRIVATE PET WALK PHOTO
app.MapPost("/pet-walks/{walkId:int}/photos", async (
    int walkId,
    HttpRequest request,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    const long maxBytes = 5 * 1024 * 1024;

    if (!request.HasFormContentType ||
        !request.ContentLength.HasValue ||
        request.ContentLength.Value > maxBytes + 65536)
        return Results.BadRequest();

    var form = await request.ReadFormAsync();
    var file = form.Files.GetFile("file");
    var description = form["description"].ToString().Trim();

    if (form.Files.Count != 1 ||
        file == null ||
        file.Length < 12 ||
        file.Length > maxBytes ||
        description.Length > 1000)
        return Results.BadRequest();

    using var stream = new MemoryStream();

    await file.CopyToAsync(stream);

    if (stream.Length > maxBytes)
        return Results.BadRequest();

    var bytes = stream.ToArray();

    var jpeg =
        bytes[0] == 0xFF &&
        bytes[1] == 0xD8 &&
        bytes[2] == 0xFF;

    var png = bytes.Take(8).SequenceEqual(
        new byte[]
        {
            137, 80, 78, 71, 13, 10, 26, 10
        });

    var webp =
        bytes[0] == 82 &&
        bytes[1] == 73 &&
        bytes[2] == 70 &&
        bytes[3] == 70 &&
        bytes[8] == 87 &&
        bytes[9] == 69 &&
        bytes[10] == 66 &&
        bytes[11] == 80;

    if (!jpeg && !png && !webp)
        return Results.BadRequest(new
        {
            message = "Yalnizca JPEG, PNG veya WebP kabul edilir."
        });

    var extension = jpeg ? "jpg" : png ? "png" : "webp";

    stream.Position = 0;

    var cloudName = Environment
        .GetEnvironmentVariable("CLOUDINARY_CLOUD_NAME")?.Trim();

    var apiKey = Environment
        .GetEnvironmentVariable("CLOUDINARY_API_KEY")?.Trim();

    var apiSecret = Environment
        .GetEnvironmentVariable("CLOUDINARY_API_SECRET")?.Trim();

    if (string.IsNullOrWhiteSpace(cloudName) ||
        string.IsNullOrWhiteSpace(apiKey) ||
        string.IsNullOrWhiteSpace(apiSecret))
        return Results.StatusCode(503);

    var cloudinary =
        new Cloudinary(new Account(
            cloudName, apiKey, apiSecret));

    string? cleanupPrefix = null;
    var committed = false;

    try
    {
        await using var transaction =
            await db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);

        var session = await db.PetWalkSessions
            .FirstOrDefaultAsync(x =>
                x.Id == walkId &&
                db.PetSitters.Any(s =>
                    s.Id == x.PetSitterId &&
                    s.OwnerUserId == userId.Value &&
                    s.IsApproved &&
                    s.IsActive));

        if (session == null)
            return Results.NotFound();

        if (session.Status != "InProgress" ||
            !session.StartedAtUtc.HasValue ||
            session.EndedAtUtc.HasValue)
            return Results.Conflict();

        var booking = await db.PetSitterBookings
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.Id == session.BookingId &&
                x.PetSitterId == session.PetSitterId &&
                x.PetId == session.PetId &&
                x.Status == "InProgress" &&
                x.PaymentStatus == "Paid");

        if (booking == null ||
            DateTime.UtcNow >= booking.EndAtUtc)
            return Results.Conflict();

        var blocked = await db.UserBlocks.AnyAsync(x =>
            (x.BlockerUserId == userId.Value &&
             x.BlockedUserId == booking.UserId) ||
            (x.BlockerUserId == booking.UserId &&
             x.BlockedUserId == userId.Value));

        if (blocked)
            return Results.Forbid();

        var count = await db.PetWalkPhotos
            .CountAsync(x => x.WalkSessionId == walkId);

        if (count >= 20)
            return Results.Conflict(new
            {
                message = "Fotograf sinirina ulasildi."
            });

        var photo = new LoyalAnimal.Shared.PetWalkPhoto
        {
            WalkSessionId = walkId,
            UploadedByUserId = userId.Value,
            Description = description,
            PhotoUrl = "",
            CreatedAtUtc = DateTime.UtcNow
        };

        db.PetWalkPhotos.Add(photo);

        await db.SaveChangesAsync();

        var publicId =
            $"photo_{photo.Id}_{Guid.NewGuid():N}";

        cleanupPrefix =
            $"loyalanimal/pet-walks/{publicId}";

        var uploadParams = new ImageUploadParams
        {
            File = new FileDescription(
                $"photo.{extension}", stream),
            Folder = "loyalanimal/pet-walks",
            PublicId = publicId,
            Type = "authenticated",
            Overwrite = false
        };

        var uploadResult =
            await cloudinary.UploadAsync(uploadParams);

        if (uploadResult == null ||
            uploadResult.Error != null ||
            string.IsNullOrWhiteSpace(uploadResult.PublicId))
            return Results.StatusCode(502);

        if (uploadResult.PublicId != cleanupPrefix)
            return Results.StatusCode(502);

        if (DateTime.UtcNow >= booking.EndAtUtc)
            return Results.Conflict();

        // Store the private asset identifier, not a public URL.
        photo.PhotoUrl = uploadResult.PublicId;

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        committed = true;

        return Results.Ok(new
        {
            success = true,
            photo.Id,
            photo.WalkSessionId,
            photo.Description,
            photo.CreatedAtUtc
        });
    }
    catch (Exception ex)
        when (IsPetWalkDatabaseConflict(ex))
    {
        return Results.Conflict();
    }
    finally
    {
        if (!committed && cleanupPrefix != null)
        {
            try
            {
                db.ChangeTracker.Clear();

                var saved = await db.PetWalkPhotos
                    .AsNoTracking()
                    .AnyAsync(x => x.PhotoUrl == cleanupPrefix);

                if (!saved)
                {
                    db.CloudinaryDeletionJobs.Add(
                        new LoyalAnimal.Server.Models.CloudinaryDeletionJob
                        {
                            PublicIdPrefix = cleanupPrefix,
                            CreatedAtUtc = DateTime.UtcNow,
                            NextAttemptAtUtc = DateTime.UtcNow
                        });

                    await db.SaveChangesAsync();
                }
            }
            catch (Exception cleanupError)
            {
                app.Logger.LogError(
                    cleanupError,
                    "Private walk photo cleanup failed: {Asset}",
                    cleanupPrefix);
            }
        }
    }
}).DisableAntiforgery().RequireAuthorization();


// LIST PRIVATE PET WALK PHOTOS
app.MapGet("/pet-walks/{walkId:int}/photos", async (
    int walkId,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var access = await (
        from walk in db.PetWalkSessions.AsNoTracking()
        join booking in db.PetSitterBookings.AsNoTracking()
            on walk.BookingId equals booking.Id
        join sitter in db.PetSitters.AsNoTracking()
            on walk.PetSitterId equals sitter.Id
        where walk.Id == walkId &&
              booking.PetSitterId == sitter.Id &&
              booking.PetId == walk.PetId &&
              (booking.UserId == userId.Value ||
               sitter.OwnerUserId == userId.Value)
        select new
        {
            CustomerId = booking.UserId,
            SitterUserId = sitter.OwnerUserId
        }
    ).FirstOrDefaultAsync();

    if (access == null)
        return Results.NotFound();

    var blocked = await db.UserBlocks.AnyAsync(x =>
        (x.BlockerUserId == access.CustomerId &&
         x.BlockedUserId == access.SitterUserId) ||
        (x.BlockerUserId == access.SitterUserId &&
         x.BlockedUserId == access.CustomerId));

    if (blocked)
        return Results.Forbid();

    var photos = await db.PetWalkPhotos
        .AsNoTracking()
        .Where(x =>
            x.WalkSessionId == walkId &&
            x.PhotoUrl != "")
        .OrderByDescending(x => x.CreatedAtUtc)
        .ThenByDescending(x => x.Id)
        .Take(20)
        .Select(x => new
        {
            x.Id,
            x.WalkSessionId,
            x.UploadedByUserId,
            x.Description,
            x.CreatedAtUtc
        })
        .ToListAsync();

    return Results.Ok(new
    {
        walkId,
        items = photos
    });
}).RequireAuthorization();


// DELETE PRIVATE PET WALK PHOTO
app.MapDelete(
    "/pet-walks/{walkId:int}/photos/{photoId:int}",
    async (
        int walkId,
        int photoId,
        AppDbContext db,
        System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    try
    {
        await using var transaction =
            await db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);

        var photo = await db.PetWalkPhotos
            .FirstOrDefaultAsync(x =>
                x.Id == photoId &&
                x.WalkSessionId == walkId &&
                x.UploadedByUserId == userId.Value &&
                db.PetWalkSessions.Any(w =>
                    w.Id == walkId &&
                    db.PetSitters.Any(s =>
                        s.Id == w.PetSitterId &&
                        s.OwnerUserId == userId.Value)));

        if (photo == null)
            return Results.NotFound();

        var expectedPrefix =
            $"loyalanimal/pet-walks/photo_{photo.Id}_";

        if (!string.IsNullOrWhiteSpace(photo.PhotoUrl))
        {
            if (!photo.PhotoUrl.StartsWith(
                    expectedPrefix,
                    StringComparison.Ordinal))
                return Results.Conflict();

            var suffix =
                photo.PhotoUrl.Substring(expectedPrefix.Length);

            if (!Guid.TryParseExact(suffix, "N", out _))
                return Results.Conflict();

            db.CloudinaryDeletionJobs.Add(
                new LoyalAnimal.Server.Models.CloudinaryDeletionJob
                {
                    PublicIdPrefix = photo.PhotoUrl,
                    CreatedAtUtc = DateTime.UtcNow,
                    NextAttemptAtUtc = DateTime.UtcNow
                });
        }

        db.PetWalkPhotos.Remove(photo);

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return Results.Ok(new
        {
            success = true,
            photoId
        });
    }
    catch (Exception ex)
        when (IsPetWalkDatabaseConflict(ex))
    {
        return Results.Conflict();
    }
}).RequireAuthorization();


// READ PRIVATE PET WALK PHOTO CONTENT
app.MapGet(
    "/pet-walks/{walkId:int}/photos/{photoId:int}/content",
    async (
        int walkId,
        int photoId,
        AppDbContext db,
        HttpContext context,
        System.Security.Claims.ClaimsPrincipal principal) =>
{
    context.Response.Headers["Cache-Control"] =
        "private, no-store, max-age=0";

    context.Response.Headers["Pragma"] = "no-cache";

    context.Response.Headers["X-Content-Type-Options"] =
        "nosniff";

    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var access = await (
        from photo in db.PetWalkPhotos.AsNoTracking()
        join walk in db.PetWalkSessions.AsNoTracking()
            on photo.WalkSessionId equals walk.Id
        join booking in db.PetSitterBookings.AsNoTracking()
            on walk.BookingId equals booking.Id
        join sitter in db.PetSitters.AsNoTracking()
            on walk.PetSitterId equals sitter.Id
        where photo.Id == photoId &&
              walk.Id == walkId &&
              booking.PetSitterId == sitter.Id &&
              booking.PetId == walk.PetId &&
              (booking.UserId == userId.Value ||
               sitter.OwnerUserId == userId.Value)
        select new
        {
            photo.PhotoUrl,
            CustomerId = booking.UserId,
            SitterUserId = sitter.OwnerUserId
        }
    ).FirstOrDefaultAsync();

    if (access == null ||
        string.IsNullOrWhiteSpace(access.PhotoUrl))
        return Results.NotFound();

    var blocked = await db.UserBlocks.AnyAsync(x =>
        (x.BlockerUserId == access.CustomerId &&
         x.BlockedUserId == access.SitterUserId) ||
        (x.BlockerUserId == access.SitterUserId &&
         x.BlockedUserId == access.CustomerId));

    if (blocked)
        return Results.Forbid();

    var prefix =
        $"loyalanimal/pet-walks/photo_{photoId}_";

    if (!access.PhotoUrl.StartsWith(
            prefix, StringComparison.Ordinal))
        return Results.NotFound();

    if (!Guid.TryParseExact(
            access.PhotoUrl.Substring(prefix.Length),
            "N", out _))
        return Results.NotFound();

    var cloudName = Environment
        .GetEnvironmentVariable("CLOUDINARY_CLOUD_NAME")?.Trim();

    var apiKey = Environment
        .GetEnvironmentVariable("CLOUDINARY_API_KEY")?.Trim();

    var apiSecret = Environment
        .GetEnvironmentVariable("CLOUDINARY_API_SECRET")?.Trim();

    if (string.IsNullOrWhiteSpace(cloudName) ||
        string.IsNullOrWhiteSpace(apiKey) ||
        string.IsNullOrWhiteSpace(apiSecret))
        return Results.StatusCode(503);

    var cloudinary =
        new Cloudinary(new Account(
            cloudName, apiKey, apiSecret));

    var transformation = new Transformation()
        .Width(1600)
        .Height(1600)
        .Crop("limit")
        .FetchFormat("jpg");

    var signedUrl = cloudinary.Api.UrlImgUp
        .Type("authenticated")
        .Secure(true)
        .Signed(true)
        .Transform(transformation)
        .BuildUrl(access.PhotoUrl + ".jpg");

    if (!Uri.TryCreate(
            signedUrl, UriKind.Absolute, out var uri) ||
        uri.Scheme != Uri.UriSchemeHttps ||
        !string.Equals(
            uri.Host,
            "res.cloudinary.com",
            StringComparison.OrdinalIgnoreCase) ||
        !uri.IsDefaultPort ||
        !string.IsNullOrEmpty(uri.UserInfo))
        return Results.StatusCode(502);

    const int maxBytes = 5 * 1024 * 1024;

    using var timeout =
        CancellationTokenSource.CreateLinkedTokenSource(
            context.RequestAborted);

    timeout.CancelAfter(TimeSpan.FromSeconds(20));

    using var handler = new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false
    };

    using var client = new HttpClient(handler);

    try
    {
        using var response = await client.GetAsync(
            uri,
            HttpCompletionOption.ResponseHeadersRead,
            timeout.Token);

        if (!response.IsSuccessStatusCode)
            return Results.StatusCode(502);

        var contentType =
            response.Content.Headers.ContentType?.MediaType;

        if (!string.Equals(
                contentType,
                "image/jpeg",
                StringComparison.OrdinalIgnoreCase))
            return Results.StatusCode(502);

        if (response.Content.Headers.ContentLength > maxBytes)
            return Results.StatusCode(502);

        await using var input =
            await response.Content.ReadAsStreamAsync(
                timeout.Token);

        using var output = new MemoryStream();

        var buffer = new byte[81920];

        while (true)
        {
            var read = await input.ReadAsync(
                buffer.AsMemory(),
                timeout.Token);

            if (read == 0)
                break;

            if (output.Length + read > maxBytes)
                return Results.StatusCode(502);

            await output.WriteAsync(
                buffer.AsMemory(0, read),
                timeout.Token);
        }

        var bytes = output.ToArray();

        if (bytes.Length < 4 ||
            bytes[0] != 0xFF ||
            bytes[1] != 0xD8 ||
            bytes[2] != 0xFF)
            return Results.StatusCode(502);

        return Results.File(bytes, "image/jpeg");
    }
    catch (OperationCanceledException)
        when (!context.RequestAborted.IsCancellationRequested)
    {
        return Results.StatusCode(504);
    }
    catch (HttpRequestException)
    {
        return Results.StatusCode(502);
    }
    catch (System.IO.IOException)
    {
        return Results.StatusCode(502);
    }
}).RequireAuthorization();


// CREATE PET SITTER REVIEW
app.MapPost("/pet-sitters/reviews", async (
    LoyalAnimal.Shared.PetSitterReview input,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var comment = (input.Comment ?? "").Trim();

    if (input.BookingId <= 0 ||
        input.Rating < 1 ||
        input.Rating > 5 ||
        comment.Length > 2000)
        return Results.BadRequest();

    try
    {
        await using var transaction =
            await db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);

        var booking = await db.PetSitterBookings
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.Id == input.BookingId &&
                x.UserId == userId.Value);

        if (booking == null)
            return Results.NotFound();

        if (booking.Status != "Completed" ||
            booking.PaymentStatus != "Paid")
            return Results.Conflict(new
            {
                message = "Yalnizca tamamlanmis ve odenmis rezervasyonlar degerlendirilebilir."
            });

        var sitter = await db.PetSitters
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.Id == booking.PetSitterId);

        if (sitter == null)
            return Results.NotFound();

        if (sitter.OwnerUserId == userId.Value)
            return Results.Forbid();

        var blocked = await db.UserBlocks.AnyAsync(x =>
            (x.BlockerUserId == userId.Value &&
             x.BlockedUserId == sitter.OwnerUserId) ||
            (x.BlockerUserId == sitter.OwnerUserId &&
             x.BlockedUserId == userId.Value));

        if (blocked)
            return Results.Forbid();

        var exists = await db.PetSitterReviews.AnyAsync(x =>
            x.BookingId == booking.Id);

        if (exists)
            return Results.Conflict(new
            {
                message = "Bu rezervasyon zaten degerlendirildi."
            });

        var review = new LoyalAnimal.Shared.PetSitterReview
        {
            PetSitterId = booking.PetSitterId,
            BookingId = booking.Id,
            UserId = userId.Value,
            Rating = input.Rating,
            Comment = comment,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.PetSitterReviews.Add(review);

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return Results.Ok(new
        {
            success = true,
            review.Id,
            review.PetSitterId,
            review.Rating,
            review.Comment,
            review.CreatedAtUtc
        });
    }
    catch (Exception ex)
        when (IsPetWalkDatabaseConflict(ex))
    {
        return Results.Conflict();
    }
}).RequireAuthorization();


// LIST PET SITTER REVIEWS
app.MapGet("/pet-sitters/{sitterId:int}/reviews", async (
    int sitterId,
    AppDbContext db,
    int page = 1,
    int pageSize = 20) =>
{
    if (page < 1 ||
        page > 10000 ||
        pageSize < 1 ||
        pageSize > 100)
        return Results.BadRequest();

    var exists = await db.PetSitters.AnyAsync(x =>
        x.Id == sitterId &&
        x.IsApproved &&
        x.IsActive);

    if (!exists)
        return Results.NotFound();

    var query = db.PetSitterReviews
        .AsNoTracking()
        .Where(x => x.PetSitterId == sitterId);

    var total = await query.CountAsync();

    var items = await query
        .OrderByDescending(x => x.CreatedAtUtc)
        .ThenByDescending(x => x.Id)
        .Skip((page - 1) * pageSize)
        .Take(pageSize)
        .Select(x => new
        {
            x.Id,
            x.Rating,
            x.Comment,
            x.CreatedAtUtc
        })
        .ToListAsync();

    return Results.Ok(new
    {
        sitterId,
        total,
        page,
        pageSize,
        items
    });
});


// PET SITTER RATING SUMMARY
app.MapGet("/pet-sitters/{sitterId:int}/rating", async (
    int sitterId,
    AppDbContext db) =>
{
    var exists = await db.PetSitters.AnyAsync(x =>
        x.Id == sitterId &&
        x.IsApproved &&
        x.IsActive);

    if (!exists)
        return Results.NotFound();

    var grouped = await db.PetSitterReviews
        .AsNoTracking()
        .Where(x =>
            x.PetSitterId == sitterId &&
            x.Rating >= 1 &&
            x.Rating <= 5)
        .GroupBy(x => x.Rating)
        .Select(g => new
        {
            Rating = g.Key,
            Count = g.Count()
        })
        .ToListAsync();

    var total = grouped.Sum(x => x.Count);

    var average = total == 0
        ? 0.0
        : Math.Round(
            grouped.Sum(x =>
                (double)x.Rating * x.Count) / total,
            2);

    var distribution = Enumerable.Range(1, 5)
        .Select(rating => new
        {
            rating,
            count = grouped
                .Where(x => x.Rating == rating)
                .Sum(x => x.Count)
        })
        .ToList();

    return Results.Ok(new
    {
        sitterId,
        averageRating = average,
        totalReviews = total,
        distribution
    });
});


// PET CARE REMINDER VALIDATION
bool IsValidPetCareReminder(
    LoyalAnimal.Shared.PetCareReminder input)
{
    var allowedTypes = new[]
    {
        "Food",
        "Water",
        "Medication",
        "Vaccination",
        "Walking",
        "Grooming",
        "VetVisit",
        "Weight",
        "Other"
    };

    var now = DateTime.UtcNow;

    return input.PetId > 0 &&
        !string.IsNullOrWhiteSpace(input.Title) &&
        input.Title.Trim().Length <= 150 &&
        (input.Description ?? "").Length <= 2000 &&
        allowedTypes.Contains(input.CareType) &&
        input.ScheduledAtUtc.Kind == DateTimeKind.Utc &&
        input.ScheduledAtUtc > now &&
        input.ScheduledAtUtc <= now.AddYears(2);
}


// CREATE PET CARE REMINDER
app.MapPost("/pet-care-reminders", async (
    LoyalAnimal.Shared.PetCareReminder input,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    if (!IsValidPetCareReminder(input))
        return Results.BadRequest();

    try
    {
        await using var transaction =
            await db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);

        var ownsPet = await db.Pets.AnyAsync(x =>
            x.Id == input.PetId &&
            x.OwnerUserId == userId.Value);

        if (!ownsPet)
            return Results.NotFound();

        if (input.BookingId.HasValue)
        {
            var validBooking =
                await db.PetSitterBookings.AnyAsync(x =>
                    x.Id == input.BookingId.Value &&
                    x.UserId == userId.Value &&
                    x.PetId == input.PetId &&
                    x.Status != "Cancelled" &&
                    x.Status != "Rejected");

            if (!validBooking)
                return Results.BadRequest();
        }

        var count = await db.PetCareReminders.CountAsync(x =>
            x.OwnerUserId == userId.Value &&
            !x.IsCompleted);

        if (count >= 500)
            return Results.Conflict(new
            {
                message = "Aktif hatirlatici sinirina ulasildi."
            });

        var reminder =
            new LoyalAnimal.Shared.PetCareReminder
            {
                PetId = input.PetId,
                OwnerUserId = userId.Value,
                BookingId = input.BookingId,
                Title = input.Title.Trim(),
                Description = (input.Description ?? "").Trim(),
                CareType = input.CareType,
                ScheduledAtUtc = input.ScheduledAtUtc,
                IsCompleted = false,
                CompletedAtUtc = null,
                CreatedAtUtc = DateTime.UtcNow
            };

        db.PetCareReminders.Add(reminder);

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return Results.Ok(reminder);
    }
    catch (Exception ex)
        when (IsPetWalkDatabaseConflict(ex))
    {
        return Results.Conflict();
    }
}).RequireAuthorization();


// LIST PET CARE REMINDERS
app.MapGet("/pet-care-reminders", async (
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal,
    int? petId = null,
    bool? completed = null,
    int page = 1,
    int pageSize = 50) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    if (page < 1 ||
        page > 10000 ||
        pageSize < 1 ||
        pageSize > 100 ||
        (petId.HasValue && petId.Value <= 0))
        return Results.BadRequest();

    var query = db.PetCareReminders
        .AsNoTracking()
        .Where(x =>
            x.OwnerUserId == userId.Value &&
            db.Pets.Any(p =>
                p.Id == x.PetId &&
                p.OwnerUserId == userId.Value));

    if (petId.HasValue)
        query = query.Where(x =>
            x.PetId == petId.Value);

    if (completed.HasValue)
        query = query.Where(x =>
            x.IsCompleted == completed.Value);

    var total = await query.CountAsync();

    var items = await query
        .OrderBy(x => x.IsCompleted)
        .ThenBy(x => x.ScheduledAtUtc)
        .ThenBy(x => x.Id)
        .Skip((page - 1) * pageSize)
        .Take(pageSize)
        .ToListAsync();

    return Results.Ok(new
    {
        total,
        page,
        pageSize,
        items
    });
}).RequireAuthorization();


// UPDATE PET CARE REMINDER
app.MapPut("/pet-care-reminders/{reminderId:int}", async (
    int reminderId,
    LoyalAnimal.Shared.PetCareReminder input,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    if (!IsValidPetCareReminder(input))
        return Results.BadRequest();

    var title = input.Title.Trim();
    var description = (input.Description ?? "").Trim();

    var affected = await db.PetCareReminders
        .Where(x =>
            x.Id == reminderId &&
            x.OwnerUserId == userId.Value &&
            x.PetId == input.PetId &&
            !x.IsCompleted &&
            db.Pets.Any(p =>
                p.Id == x.PetId &&
                p.OwnerUserId == userId.Value))
        .ExecuteUpdateAsync(setters => setters
            .SetProperty(x => x.Title, title)
            .SetProperty(x => x.Description, description)
            .SetProperty(x => x.CareType, input.CareType)
            .SetProperty(x => x.ScheduledAtUtc,
                input.ScheduledAtUtc));

    if (affected == 0)
        return Results.NotFound();

    return Results.Ok(new
    {
        success = true,
        reminderId
    });
}).RequireAuthorization();


// COMPLETE PET CARE REMINDER
app.MapPost(
    "/pet-care-reminders/{reminderId:int}/complete",
    async (
        int reminderId,
        AppDbContext db,
        System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var now = DateTime.UtcNow;

    var affected = await db.PetCareReminders
        .Where(x =>
            x.Id == reminderId &&
            x.OwnerUserId == userId.Value &&
            !x.IsCompleted &&
            db.Pets.Any(p =>
                p.Id == x.PetId &&
                p.OwnerUserId == userId.Value))
        .ExecuteUpdateAsync(setters => setters
            .SetProperty(x => x.IsCompleted, true)
            .SetProperty(x => x.CompletedAtUtc,
                (DateTime?)now));

    if (affected == 0)
    {
        var alreadyCompleted =
            await db.PetCareReminders.AnyAsync(x =>
                x.Id == reminderId &&
                x.OwnerUserId == userId.Value &&
                x.IsCompleted &&
                db.Pets.Any(p =>
                    p.Id == x.PetId &&
                    p.OwnerUserId == userId.Value));

        if (!alreadyCompleted)
            return Results.NotFound();
    }

    return Results.Ok(new
    {
        success = true,
        reminderId,
        isCompleted = true
    });
}).RequireAuthorization();


// DELETE PET CARE REMINDER
app.MapDelete(
    "/pet-care-reminders/{reminderId:int}",
    async (
        int reminderId,
        AppDbContext db,
        System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var affected = await db.PetCareReminders
        .Where(x =>
            x.Id == reminderId &&
            x.OwnerUserId == userId.Value)
        .ExecuteDeleteAsync();

    if (affected == 0)
        return Results.NotFound();

    return Results.Ok(new
    {
        success = true,
        reminderId
    });
}).RequireAuthorization();


// START NON-WALK PET CARE SERVICE
app.MapPost(
    "/pet-sitters/bookings/{bookingId:int}/start-care",
    async (
        int bookingId,
        AppDbContext db,
        System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    try
    {
        await using var transaction =
            await db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);

        var booking = await db.PetSitterBookings
            .FirstOrDefaultAsync(x =>
                x.Id == bookingId &&
                db.PetSitters.Any(s =>
                    s.Id == x.PetSitterId &&
                    s.OwnerUserId == userId.Value &&
                    s.IsApproved &&
                    s.IsActive));

        if (booking == null)
            return Results.NotFound();

        var now = DateTime.UtcNow;

        if (booking.Status != "Approved" ||
            booking.PaymentStatus != "Paid" ||
            now < booking.StartAtUtc ||
            now >= booking.EndAtUtc)
            return Results.Conflict();

        var service = await db.PetSitterServices
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.Id == booking.ServiceId &&
                x.PetSitterId == booking.PetSitterId);

        var allowedTypes = new[]
        {
            "HomeVisit",
            "PetSitting",
            "DayCare",
            "OvernightCare"
        };

        if (service == null ||
            !allowedTypes.Contains(service.ServiceType))
            return Results.Conflict();

        var ownsPet = await db.Pets.AnyAsync(x =>
            x.Id == booking.PetId &&
            x.OwnerUserId == booking.UserId);

        if (!ownsPet)
            return Results.Conflict();

        var blocked = await db.UserBlocks.AnyAsync(x =>
            (x.BlockerUserId == userId.Value &&
             x.BlockedUserId == booking.UserId) ||
            (x.BlockerUserId == booking.UserId &&
             x.BlockedUserId == userId.Value));

        if (blocked)
            return Results.Forbid();

        var activeBooking =
            await db.PetSitterBookings.AnyAsync(x =>
                x.Id != bookingId &&
                x.Status == "InProgress" &&
                (x.PetSitterId == booking.PetSitterId ||
                 x.PetId == booking.PetId));

        if (activeBooking)
            return Results.Conflict();

        var existingWalk =
            await db.PetWalkSessions.AnyAsync(x =>
                x.BookingId == bookingId);

        if (existingWalk)
            return Results.Conflict();

        booking.Status = "InProgress";

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return Results.Ok(new
        {
            success = true,
            bookingId,
            status = booking.Status
        });
    }
    catch (Exception ex)
        when (IsPetWalkDatabaseConflict(ex))
    {
        return Results.Conflict();
    }
}).RequireAuthorization();


// COMPLETE NON-WALK PET CARE SERVICE
app.MapPost(
    "/pet-sitters/bookings/{bookingId:int}/finish-care",
    async (
        int bookingId,
        AppDbContext db,
        System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    try
    {
        await using var transaction =
            await db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);

        var booking = await db.PetSitterBookings
            .FirstOrDefaultAsync(x =>
                x.Id == bookingId &&
                db.PetSitters.Any(s =>
                    s.Id == x.PetSitterId &&
                    s.OwnerUserId == userId.Value));

        if (booking == null)
            return Results.NotFound();

        if (booking.Status != "InProgress" ||
            booking.PaymentStatus != "Paid")
            return Results.Conflict();

        var existingWalk =
            await db.PetWalkSessions.AnyAsync(x =>
                x.BookingId == bookingId);

        if (existingWalk)
            return Results.Conflict(new
            {
                message = "Yuruyus kendi API uzerinden tamamlanmalidir."
            });

        if (DateTime.UtcNow < booking.EndAtUtc)
            return Results.Conflict(new
            {
                message = "Planlanan bakim suresi henuz tamamlanmadi."
            });

        booking.Status = "Completed";

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return Results.Ok(new
        {
            success = true,
            bookingId,
            status = booking.Status
        });
    }
    catch (Exception ex)
        when (IsPetWalkDatabaseConflict(ex))
    {
        return Results.Conflict();
    }
}).RequireAuthorization();


// EXPIRE UNPAID PET SITTER BOOKINGS
app.MapPost("/pet-sitters/bookings/expire", async (
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var now = DateTime.UtcNow;

    try
    {
        await using var transaction =
            await db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);

        var expired = await db.PetSitterBookings
            .Where(x =>
                x.PaymentStatus == "Unpaid" &&
                (x.Status == "Pending" ||
                 x.Status == "Approved") &&
                x.StartAtUtc <= now &&
                (x.UserId == userId.Value ||
                 db.PetSitters.Any(s =>
                     s.Id == x.PetSitterId &&
                     s.OwnerUserId == userId.Value)) &&
                !db.PetWalkSessions.Any(w =>
                    w.BookingId == x.Id))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.Status, "Cancelled"));

        await transaction.CommitAsync();

        return Results.Ok(new
        {
            success = true,
            expiredCount = expired,
            processedAtUtc = now
        });
    }
    catch (Exception ex)
        when (IsPetWalkDatabaseConflict(ex))
    {
        return Results.Conflict();
    }
}).RequireAuthorization();

// PET VACCINATION CREATE
app.MapPost("/pets/{petId:int}/vaccinations", async (
    int petId,
    LoyalAnimal.Shared.PetVaccination input,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var ownsPet = await db.Pets.AnyAsync(p =>
        p.Id == petId && p.OwnerUserId == userId.Value);

    if (!ownsPet)
        return Results.NotFound();

    var vaccineName = input.VaccineName?.Trim() ?? "";
    var veterinarianName = input.VeterinarianName?.Trim() ?? "";
    var notes = input.Notes?.Trim() ?? "";

    if (vaccineName.Length == 0 || vaccineName.Length > 150)
        return Results.BadRequest(new { message = "Gecerli asi adi gerekli." });

    if (veterinarianName.Length > 150 || notes.Length > 2000)
        return Results.BadRequest(new { message = "Metin alani cok uzun." });

    if (input.VaccinationDateUtc == default ||
        input.VaccinationDateUtc.Kind != DateTimeKind.Utc ||
        (input.NextDueDateUtc.HasValue &&
         (input.NextDueDateUtc.Value.Kind != DateTimeKind.Utc ||
          input.NextDueDateUtc.Value < input.VaccinationDateUtc)))
        return Results.BadRequest(new { message = "Gecerli UTC asi tarihleri gerekli." });

    var vaccination = new LoyalAnimal.Shared.PetVaccination
    {
        PetId = petId,
        OwnerUserId = userId.Value,
        VaccineName = vaccineName,
        VaccinationDateUtc = input.VaccinationDateUtc,
        NextDueDateUtc = input.NextDueDateUtc,
        VeterinarianName = veterinarianName,
        Notes = notes,
        CreatedAtUtc = DateTime.UtcNow
    };

    db.PetVaccinations.Add(vaccination);
    await db.SaveChangesAsync();

    return Results.Created(
        $"/pets/{petId}/vaccinations/{vaccination.Id}",
        vaccination);
}).RequireAuthorization();

// PET VACCINATION LIST
app.MapGet("/pets/{petId:int}/vaccinations", async (
    int petId,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var ownsPet = await db.Pets.AnyAsync(p =>
        p.Id == petId && p.OwnerUserId == userId.Value);

    if (!ownsPet)
        return Results.NotFound();

    var vaccinations = await db.PetVaccinations
        .AsNoTracking()
        .Where(v =>
            v.PetId == petId &&
            v.OwnerUserId == userId.Value)
        .OrderBy(v => v.NextDueDateUtc == null)
        .ThenBy(v => v.NextDueDateUtc)
        .ThenByDescending(v => v.VaccinationDateUtc)
        .ToListAsync();

    return Results.Ok(vaccinations);
}).RequireAuthorization();

// PET VACCINATION UPDATE
app.MapPut("/pets/{petId:int}/vaccinations/{vaccinationId:int}", async (
    int petId,
    int vaccinationId,
    LoyalAnimal.Shared.PetVaccination input,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var ownsPet = await db.Pets.AnyAsync(p =>
        p.Id == petId && p.OwnerUserId == userId.Value);

    if (!ownsPet)
        return Results.NotFound();

    var vaccination = await db.PetVaccinations.FirstOrDefaultAsync(v =>
        v.Id == vaccinationId &&
        v.PetId == petId &&
        v.OwnerUserId == userId.Value);

    if (vaccination is null)
        return Results.NotFound();

    var name = input.VaccineName?.Trim() ?? "";
    var veterinarian = input.VeterinarianName?.Trim() ?? "";
    var notes = input.Notes?.Trim() ?? "";

    if (name.Length == 0 || name.Length > 150)
        return Results.BadRequest(new { message = "Gecerli asi adi gerekli." });

    if (veterinarian.Length > 150 || notes.Length > 2000)
        return Results.BadRequest(new { message = "Metin alani cok uzun." });

    if (input.VaccinationDateUtc == default ||
        input.VaccinationDateUtc.Kind != DateTimeKind.Utc ||
        (input.NextDueDateUtc.HasValue &&
         (input.NextDueDateUtc.Value.Kind != DateTimeKind.Utc ||
          input.NextDueDateUtc.Value < input.VaccinationDateUtc)))
        return Results.BadRequest(new { message = "Gecerli UTC asi tarihleri gerekli." });

    vaccination.VaccineName = name;
    vaccination.VaccinationDateUtc = input.VaccinationDateUtc;
    vaccination.NextDueDateUtc = input.NextDueDateUtc;
    vaccination.VeterinarianName = veterinarian;
    vaccination.Notes = notes;

    await db.SaveChangesAsync();

    return Results.Ok(vaccination);
}).RequireAuthorization();

// PET VACCINATION DELETE
app.MapDelete("/pets/{petId:int}/vaccinations/{vaccinationId:int}", async (
    int petId,
    int vaccinationId,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var ownsPet = await db.Pets.AnyAsync(p =>
        p.Id == petId && p.OwnerUserId == userId.Value);

    if (!ownsPet)
        return Results.NotFound();

    var vaccination = await db.PetVaccinations.FirstOrDefaultAsync(v =>
        v.Id == vaccinationId &&
        v.PetId == petId &&
        v.OwnerUserId == userId.Value);

    if (vaccination is null)
        return Results.NotFound();

    db.PetVaccinations.Remove(vaccination);
    await db.SaveChangesAsync();

    return Results.NoContent();
}).RequireAuthorization();


// PET WEIGHT MEASUREMENTS

app.MapPost("/pet-weight-measurements", async (
    LoyalAnimal.Shared.PetWeightMeasurement input,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var notes = input.Notes?.Trim() ?? "";
    var now = DateTime.UtcNow;

    if (input.PetId <= 0 ||
        input.WeightGrams < 1 ||
        input.WeightGrams > 2000000 ||
        input.MeasuredAtUtc.Kind != DateTimeKind.Utc ||
        input.MeasuredAtUtc > now ||
        input.MeasuredAtUtc < now.AddYears(-50) ||
        notes.Length > 1000)
    {
        return Results.BadRequest(new
        {
            message = "Gecersiz kilo olcumu."
        });
    }

    await using var transaction =
        await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable);

    var ownsPet = await db.Pets.AnyAsync(x =>
        x.Id == input.PetId &&
        x.OwnerUserId == userId.Value);

    if (!ownsPet)
        return Results.NotFound();

    var count = await db.PetWeightMeasurements.CountAsync(x =>
        x.PetId == input.PetId);

    if (count >= 10000)
    {
        return Results.BadRequest(new
        {
            message = "Olcum kaydi sinirina ulasildi."
        });
    }

    var measurement =
        new LoyalAnimal.Shared.PetWeightMeasurement
        {
            PetId = input.PetId,
            OwnerUserId = userId.Value,
            WeightGrams = input.WeightGrams,
            MeasuredAtUtc = input.MeasuredAtUtc,
            Notes = notes,
            CreatedAtUtc = now
        };

    db.PetWeightMeasurements.Add(measurement);

    await db.SaveChangesAsync();
    await transaction.CommitAsync();

    return Results.Created(
        $"/pet-weight-measurements/{measurement.Id}",
        measurement);
}).RequireAuthorization();


app.MapGet("/pet-weight-measurements", async (
    int petId,
    int? page,
    int? pageSize,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var currentPage = page ?? 1;
    var size = pageSize ?? 50;

    if (petId <= 0 ||
        currentPage < 1 ||
        currentPage > 10000 ||
        size < 1 ||
        size > 100)
    {
        return Results.BadRequest();
    }

    var ownsPet = await db.Pets.AnyAsync(x =>
        x.Id == petId &&
        x.OwnerUserId == userId.Value);

    if (!ownsPet)
        return Results.NotFound();

    var query = db.PetWeightMeasurements
        .AsNoTracking()
        .Where(x =>
            x.PetId == petId &&
            x.OwnerUserId == userId.Value &&
            db.Pets.Any(p =>
                p.Id == x.PetId &&
                p.OwnerUserId == userId.Value));

    var total = await query.CountAsync();

    var items = await query
        .OrderByDescending(x => x.MeasuredAtUtc)
        .ThenByDescending(x => x.Id)
        .Skip((currentPage - 1) * size)
        .Take(size)
        .ToListAsync();

    return Results.Ok(new
    {
        total,
        page = currentPage,
        pageSize = size,
        items
    });
}).RequireAuthorization();



// PET WEIGHT MEASUREMENT DETAILS

app.MapGet("/pet-weight-measurements/{measurementId:int}", async (
    int measurementId,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    if (measurementId <= 0)
        return Results.BadRequest();

    var measurement = await db.PetWeightMeasurements
        .AsNoTracking()
        .FirstOrDefaultAsync(x =>
            x.Id == measurementId &&
            x.OwnerUserId == userId.Value &&
            db.Pets.Any(p =>
                p.Id == x.PetId &&
                p.OwnerUserId == userId.Value));

    if (measurement is null)
        return Results.NotFound();

    return Results.Ok(measurement);
}).RequireAuthorization();


app.MapPut("/pet-weight-measurements/{measurementId:int}", async (
    int measurementId,
    LoyalAnimal.Shared.PetWeightMeasurement input,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var notes = input.Notes?.Trim() ?? "";
    var now = DateTime.UtcNow;

    if (measurementId <= 0 ||
        input.PetId <= 0 ||
        input.WeightGrams < 1 ||
        input.WeightGrams > 2000000 ||
        input.MeasuredAtUtc.Kind != DateTimeKind.Utc ||
        input.MeasuredAtUtc > now ||
        input.MeasuredAtUtc < now.AddYears(-50) ||
        notes.Length > 1000)
    {
        return Results.BadRequest(new
        {
            message = "Gecersiz kilo olcumu."
        });
    }

    var affected = await db.PetWeightMeasurements
        .Where(x =>
            x.Id == measurementId &&
            x.PetId == input.PetId &&
            x.OwnerUserId == userId.Value &&
            db.Pets.Any(p =>
                p.Id == x.PetId &&
                p.OwnerUserId == userId.Value))
        .ExecuteUpdateAsync(setters => setters
            .SetProperty(x => x.WeightGrams, input.WeightGrams)
            .SetProperty(x => x.MeasuredAtUtc, input.MeasuredAtUtc)
            .SetProperty(x => x.Notes, notes));

    if (affected != 1)
        return Results.NotFound();

    return Results.Ok(new
    {
        message = "Kilo olcumu guncellendi."
    });
}).RequireAuthorization();


app.MapDelete("/pet-weight-measurements/{measurementId:int}", async (
    int measurementId,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    if (measurementId <= 0)
        return Results.BadRequest();

    var affected = await db.PetWeightMeasurements
        .Where(x =>
            x.Id == measurementId &&
            x.OwnerUserId == userId.Value &&
            db.Pets.Any(p =>
                p.Id == x.PetId &&
                p.OwnerUserId == userId.Value))
        .ExecuteDeleteAsync();

    if (affected != 1)
        return Results.NotFound();

    return Results.NoContent();
}).RequireAuthorization();



// PET WEIGHT DEVELOPMENT STATISTICS

app.MapGet("/pet-weight-measurements/summary", async (
    int petId,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    if (petId <= 0)
        return Results.BadRequest();

    var ownsPet = await db.Pets.AnyAsync(x =>
        x.Id == petId &&
        x.OwnerUserId == userId.Value);

    if (!ownsPet)
        return Results.NotFound();

    var measurements = await db.PetWeightMeasurements
        .AsNoTracking()
        .Where(x =>
            x.PetId == petId &&
            x.OwnerUserId == userId.Value &&
            db.Pets.Any(p =>
                p.Id == x.PetId &&
                p.OwnerUserId == userId.Value))
        .OrderBy(x => x.MeasuredAtUtc)
        .ThenBy(x => x.Id)
        .Select(x => new
        {
            x.Id,
            x.WeightGrams,
            x.MeasuredAtUtc
        })
        .Take(10001)
        .ToListAsync();

    if (measurements.Count > 10000)
        return Results.Conflict(new
        {
            message = "Olcum siniri asildi."
        });

    if (measurements.Count == 0)
    {
        return Results.Ok(new
        {
            petId,
            count = 0,
            hasMeasurements = false,
            hasComparison = false,
            firstWeightGrams = (int?)null,
            latestWeightGrams = (int?)null,
            minimumWeightGrams = (int?)null,
            maximumWeightGrams = (int?)null,
            averageWeightGrams = (decimal?)null,
            changeGrams = (int?)null,
            changePercentage = (decimal?)null,
            firstMeasuredAtUtc = (DateTime?)null,
            latestMeasuredAtUtc = (DateTime?)null
        });
    }

    if (measurements.Any(x =>
        x.WeightGrams < 1 ||
        x.WeightGrams > 2000000))
    {
        return Results.Conflict(new
        {
            message = "Gecersiz olcum kaydi bulundu."
        });
    }

    var first = measurements.First();
    var latest = measurements.Last();

    var hasComparison = measurements.Count >= 2;

    var changeGrams =
        latest.WeightGrams - first.WeightGrams;

    var changePercentage = Math.Round(
        changeGrams * 100m / first.WeightGrams,
        2);

    return Results.Ok(new
    {
        petId,
        count = measurements.Count,
        hasMeasurements = true,
        hasComparison,
        firstWeightGrams = first.WeightGrams,
        latestWeightGrams = latest.WeightGrams,
        minimumWeightGrams =
            measurements.Min(x => x.WeightGrams),
        maximumWeightGrams =
            measurements.Max(x => x.WeightGrams),
        averageWeightGrams = Math.Round(
            measurements.Average(x => (decimal)x.WeightGrams),
            2),
        changeGrams =
            hasComparison ? (int?)changeGrams : null,
        changePercentage =
            hasComparison ? (decimal?)changePercentage : null,
        firstMeasuredAtUtc = first.MeasuredAtUtc,
        latestMeasuredAtUtc = latest.MeasuredAtUtc
    });
}).RequireAuthorization();


app.MapGet("/debug/db", () => Results.NotFound());

// ROOT

app.MapGet("/", () =>
{
    return Results.Ok(new
    {
        success = true,
        message = "LoyalAnimal API Running"
    });
});

// REGISTER
// Legacy registration is disabled: profile fields do not prove account ownership.
app.MapPost("/users/register", () =>
    Results.StatusCode(StatusCodes.Status410Gone));



// EMAIL + PASSWORD REGISTRATION
app.MapPost("/auth/register", async (
    EmailRegisterRequest req,
    AppDbContext db) =>
{
    var email = req.Email?.Trim().ToLowerInvariant() ?? "";
    var password = req.Password ?? "";

    if (email.Length > 254 ||
        password.Length < 12 ||
        password.Length > 128 ||
        string.IsNullOrWhiteSpace(req.DisplayName) ||
        string.IsNullOrWhiteSpace(req.City) ||
        string.IsNullOrWhiteSpace(req.Gender) ||
        req.Age <= 0)
    {
        return Results.BadRequest(new
        {
            message = "Geçerli profil bilgileri ve 12-128 karakterlik parola gerekli."
        });
    }

    try
    {
        var address = new MailAddress(email);

        if (address.Address != email)
            return Results.BadRequest(new
            {
                message = "Geçersiz e-posta adresi."
            });
    }
    catch (FormatException)
    {
        return Results.BadRequest(new
        {
            message = "Geçersiz e-posta adresi."
        });
    }

    if (await db.Users.AnyAsync(u => u.Email.ToLower() == email))
    {
        return Results.Conflict(new
        {
            message = "Bu e-posta adresiyle kayıt yapılamıyor."
        });
    }

    var user = new User
    {
        Email = email,
        Username = req.DisplayName.Trim(),
        City = req.City.Trim(),
        Age = req.Age,
        Gender = req.Gender.Trim(),
        IsEmailVerified = true,
        EmailVerificationTokenHash = null,
        EmailVerificationExpiresAtUtc = null,
        CreatedAtUtc = DateTime.UtcNow
    };

    user.PasswordHash = PasswordService.Hash(user, password);

    db.Users.Add(user);
    await db.SaveChangesAsync();

    return Results.Ok(new
    {
        message = "Kayıt başarılı."
    });
});


// VERIFY EMAIL
app.MapGet("/auth/verify-email", async (
    int userId,
    string token,
    AppDbContext db) =>
{
    if (userId <= 0 ||
        string.IsNullOrWhiteSpace(token) ||
        token.Length != 64)
    {
        return Results.BadRequest("Geçersiz doğrulama bağlantısı.");
    }

    var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId);

    if (user is null)
        return Results.BadRequest("Geçersiz doğrulama bağlantısı.");

    if (user.IsEmailVerified)
        return Results.BadRequest("Bu bağlantı artık geçerli değil.");

    var valid = EmailVerificationTokenService.VerifyToken(
        token,
        user.EmailVerificationTokenHash,
        user.EmailVerificationExpiresAtUtc);

    if (!valid)
        return Results.BadRequest(
            "Doğrulama bağlantısı geçersiz veya süresi dolmuş.");

    user.IsEmailVerified = true;
    user.EmailVerificationTokenHash = null;
    user.EmailVerificationExpiresAtUtc = null;

    await db.SaveChangesAsync();

    return Results.Content(
        """
        <!doctype html>
        <html lang="tr">
        <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>LoyalAnimal - E-posta doğrulandı</title>
        </head>
        <body style="font-family:Arial,sans-serif;text-align:center;padding:48px">
            <h1>E-posta adresin doğrulandı!</h1>
            <p>LoyalAnimal uygulamasına dönerek giriş yapabilirsin.</p>
        </body>
        </html>
        """,
        "text/html; charset=utf-8");
});



// RESEND EMAIL VERIFICATION
app.MapPost("/auth/resend-verification", async (
    EmailLoginRequest req,
    AppDbContext db,
    VerificationEmailService emailService) =>
{
    var email = req.Email?.Trim().ToLowerInvariant() ?? "";
    var password = req.Password ?? "";

    if (string.IsNullOrWhiteSpace(email) ||
        string.IsNullOrWhiteSpace(password))
    {
        return Results.BadRequest(new
        {
            message = "E-posta adresi ve parola gerekli."
        });
    }

    var user = await db.Users.FirstOrDefaultAsync(
        u => u.Email.ToLower() == email);

    if (user is null ||
        string.IsNullOrWhiteSpace(user.PasswordHash) ||
        !PasswordService.Verify(user, password))
    {
        return Results.Json(
            new { message = "E-posta adresi veya parola hatalı." },
            statusCode: StatusCodes.Status401Unauthorized);
    }

    if (user.IsEmailVerified)
    {
        return Results.BadRequest(new
        {
            message = "E-posta adresi zaten doğrulanmış."
        });
    }

    // Eski hesapları yalnızca profil bilgileriyle sahiplenmeye izin verme.
    if (string.IsNullOrWhiteSpace(user.EmailVerificationTokenHash))
    {
        return Results.BadRequest(new
        {
            message = "Bu hesap için doğrulama bağlantısı oluşturulamıyor."
        });
    }

    var now = DateTime.UtcNow;
    if (user.EmailVerificationLastSentAtUtc is DateTime lastSent &&
        now - lastSent < TimeSpan.FromMinutes(5))
    {
        return Results.Json(
            new { message = "Yeni e-posta istemeden önce 5 dakika bekleyin." },
            statusCode: StatusCodes.Status429TooManyRequests);
    }

    var baseUrl = Environment.GetEnvironmentVariable("PUBLIC_API_BASE_URL");
    if (string.IsNullOrWhiteSpace(baseUrl) ||
        !Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) ||
        (uri.Scheme != Uri.UriSchemeHttps &&
         !(builder.Environment.IsDevelopment() &&
           uri.Scheme == Uri.UriSchemeHttp &&
           uri.IsLoopback)))
    {
        return Results.Problem(
            "Sunucunun doğrulama bağlantısı ayarı eksik.",
            statusCode: 503);
    }

    var token = EmailVerificationTokenService.GenerateToken();
    var verificationUrl =
        baseUrl.TrimEnd('/') +
        "/auth/verify-email?userId=" + user.Id +
        "&token=" + Uri.EscapeDataString(token);

    var previousTokenHash = user.EmailVerificationTokenHash;
    var previousExpiry = user.EmailVerificationExpiresAtUtc;
    var previousLastSent = user.EmailVerificationLastSentAtUtc;

    var newTokenHash = EmailVerificationTokenService.HashToken(token);
    var newExpiry = EmailVerificationTokenService.GetExpirationUtc();
    var reservedAt = DateTime.UtcNow;
    var cutoff = reservedAt.AddMinutes(-5);

    var updated = await db.Users
        .Where(u => u.Id == user.Id &&
                    !u.IsEmailVerified &&
                    u.EmailVerificationTokenHash == previousTokenHash &&
                    (u.EmailVerificationLastSentAtUtc == null ||
                     u.EmailVerificationLastSentAtUtc <= cutoff))
        .ExecuteUpdateAsync(setters => setters
            .SetProperty(u => u.EmailVerificationTokenHash, newTokenHash)
            .SetProperty(u => u.EmailVerificationExpiresAtUtc, newExpiry)
            .SetProperty(u => u.EmailVerificationLastSentAtUtc, reservedAt));

    if (updated != 1)
    {
        return Results.Json(
            new { message = "Yeni e-posta istemeden önce 5 dakika bekleyin." },
            statusCode: StatusCodes.Status429TooManyRequests);
    }

    try
    {
        await emailService.SendAsync(email, verificationUrl);
    }
    catch (Exception)
    {
        await db.Users
            .Where(u => u.Id == user.Id &&
                        !u.IsEmailVerified &&
                        u.EmailVerificationTokenHash == newTokenHash &&
                        u.EmailVerificationLastSentAtUtc == reservedAt)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(u => u.EmailVerificationTokenHash, previousTokenHash)
                .SetProperty(u => u.EmailVerificationExpiresAtUtc, previousExpiry)
                .SetProperty(u => u.EmailVerificationLastSentAtUtc, previousLastSent));

        return Results.Problem(
            "Doğrulama e-postası gönderilemedi. Daha sonra yeniden deneyin.",
            statusCode: 503);
    }

    return Results.Accepted(value: new
    {
        message = "Yeni doğrulama bağlantısı e-posta adresine gönderildi."
    });
});

// EMAIL + PASSWORD LOGIN
app.MapPost("/auth/login", async (
    EmailLoginRequest req,
    AppDbContext db) =>
{
    var email = req.Email?.Trim().ToLowerInvariant() ?? "";
    var password = req.Password ?? "";

    if (string.IsNullOrWhiteSpace(email) ||
        string.IsNullOrWhiteSpace(password))
    {
        return Results.BadRequest(new
        {
            message = "E-posta adresi ve parola gerekli."
        });
    }

    var user = await db.Users.FirstOrDefaultAsync(
        u => u.Email.ToLower() == email);

    if (user is null ||
        string.IsNullOrWhiteSpace(user.PasswordHash) ||
        !PasswordService.Verify(user, password))
    {
        return Results.Json(
            new { message = "E-posta adresi veya parola hatalı." },
            statusCode: StatusCodes.Status401Unauthorized);
    }

    var token = JwtTokenService.CreateToken(user);

    return Results.Ok(new
    {
        accessToken = token,
        tokenType = "Bearer",
        expiresIn = 43200,
        user = new
        {
            user.Id,
            user.Username,
            user.Email,
            user.City,
            user.Age,
            user.Gender,
            user.PhotoUrl,
            user.IsAdmin
        }
    });
});

// PETS

app.MapGet("/pets", async (
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var pets = await db.Pets
        .AsNoTracking()
        .Where(p => p.OwnerUserId == userId.Value)
        .ToListAsync();

    return Results.Ok(pets);
}).RequireAuthorization();


// PET CREATE
app.MapPost("/pets", async (
    LoyalAnimal.Shared.Pet pet,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var authenticatedUserId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (authenticatedUserId is null)
        return Results.Unauthorized();

    if (string.IsNullOrWhiteSpace(pet.Name))
        return Results.BadRequest("Pet adı gerekli.");

    pet.Id = 0;
    pet.OwnerUserId = authenticatedUserId.Value;
    pet.CreatedAtUtc = DateTime.UtcNow;

    db.Pets.Add(pet);
    await db.SaveChangesAsync();

    return Results.Created($"/pets/{pet.Id}", pet);
}).RequireAuthorization();


// PET UPDATE
app.MapPut("/pets/{id:int}", async (
    int id,
    LoyalAnimal.Shared.Pet input,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var authenticatedUserId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (authenticatedUserId is null)
        return Results.Unauthorized();

    var pet = await db.Pets.FirstOrDefaultAsync(x => x.Id == id);

    if (pet is null)
        return Results.NotFound();

    if (pet.OwnerUserId != authenticatedUserId.Value)
        return Results.Forbid();

    if (string.IsNullOrWhiteSpace(input.Name))
        return Results.BadRequest("Pet adı gerekli.");

    // Hayvanın sahibi güncelleme yoluyla değiştirilemez.
    pet.Name = input.Name;
    pet.Type = input.Type;
    pet.Breed = input.Breed;
    pet.Age = input.Age;
    pet.PhotoUrl = input.PhotoUrl;

    await db.SaveChangesAsync();

    return Results.Ok(pet);
}).RequireAuthorization();

// LOST PET LISTINGS

// List lost pets. Authentication protects contact information.
app.MapGet("/lost-pets", async (
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId = LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);
    if (userId is null)
        return Results.Unauthorized();

    var blockedIds = db.UserBlocks
        .Where(x => x.BlockerUserId == userId.Value)
        .Select(x => x.BlockedUserId);

    var listings = await db.LostPetListings
        .AsNoTracking()
        .Where(x => !blockedIds.Contains(x.OwnerUserId))
        .OrderBy(x => x.IsFound)
        .ThenByDescending(x => x.CreatedAtUtc)
        .Take(200)
        .ToListAsync();

    return Results.Ok(listings);
}).RequireAuthorization();

// View one listing.
app.MapGet("/lost-pets/{id:int}", async (
    int id,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId = LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);
    if (userId is null)
        return Results.Unauthorized();

    var listing = await db.LostPetListings
        .AsNoTracking()
        .FirstOrDefaultAsync(x => x.Id == id);

    if (listing is null)
        return Results.NotFound();

    var blocked = await db.UserBlocks.AnyAsync(x =>
        x.BlockerUserId == userId.Value &&
        x.BlockedUserId == listing.OwnerUserId);

    return blocked ? Results.NotFound() : Results.Ok(listing);
}).RequireAuthorization();

// Create listing.
app.MapPost("/lost-pets", async (
    LoyalAnimal.Shared.LostPetListing input,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId = LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);
    if (userId is null)
        return Results.Unauthorized();

    if (string.IsNullOrWhiteSpace(input.PetName) ||
        string.IsNullOrWhiteSpace(input.PetType) ||
        string.IsNullOrWhiteSpace(input.City) ||
        string.IsNullOrWhiteSpace(input.Description) ||
        string.IsNullOrWhiteSpace(input.ContactInfo))
        return Results.BadRequest(new { message = "Ad, tür, şehir, açıklama ve iletişim bilgisi gereklidir." });

    if (input.PetName.Length > 100 ||
        input.PetType.Length > 60 ||
        (input.Breed?.Length ?? 0) > 100 ||
        input.City.Length > 100 ||
        (input.District?.Length ?? 0) > 100 ||
        input.Description.Length > 3000 ||
        input.ContactInfo.Length > 200)
        return Results.BadRequest(new { message = "İlan alanlarından biri çok uzun." });

    if (input.LostAtUtc == default ||
        input.LostAtUtc > DateTime.UtcNow.AddDays(1))
        return Results.BadRequest(new { message = "Geçerli bir kaybolma tarihi girin." });

    input.Id = 0;
    input.OwnerUserId = userId.Value;
    input.PetName = input.PetName.Trim();
    input.PetType = input.PetType.Trim();
    input.Breed = (input.Breed ?? string.Empty).Trim();
    input.City = input.City.Trim();
    input.District = (input.District ?? string.Empty).Trim();
    input.Description = input.Description.Trim();
    input.ContactInfo = input.ContactInfo.Trim();
    input.PhotoUrl = string.Empty;
    input.IsFound = false;
    input.CreatedAtUtc = DateTime.UtcNow;
    input.LostAtUtc = input.LostAtUtc.ToUniversalTime();

    db.LostPetListings.Add(input);
    await db.SaveChangesAsync();

    return Results.Created($"/lost-pets/{input.Id}", input);
}).RequireAuthorization();

// Update own listing.
app.MapPut("/lost-pets/{id:int}", async (
    int id,
    LoyalAnimal.Shared.LostPetListing input,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId = LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);
    if (userId is null)
        return Results.Unauthorized();

    var listing = await db.LostPetListings.FirstOrDefaultAsync(x => x.Id == id);
    if (listing is null)
        return Results.NotFound();
    if (listing.OwnerUserId != userId.Value)
        return Results.Forbid();

    if (string.IsNullOrWhiteSpace(input.PetName) ||
        string.IsNullOrWhiteSpace(input.PetType) ||
        string.IsNullOrWhiteSpace(input.City) ||
        string.IsNullOrWhiteSpace(input.Description) ||
        string.IsNullOrWhiteSpace(input.ContactInfo))
        return Results.BadRequest(new { message = "Zorunlu alanları doldurun." });

    if (input.PetName.Length > 100 ||
        input.PetType.Length > 60 ||
        (input.Breed?.Length ?? 0) > 100 ||
        input.City.Length > 100 ||
        (input.District?.Length ?? 0) > 100 ||
        input.Description.Length > 3000 ||
        input.ContactInfo.Length > 200)
        return Results.BadRequest(new { message = "İlan alanlarından biri çok uzun." });

    if (input.LostAtUtc == default ||
        input.LostAtUtc > DateTime.UtcNow.AddDays(1))
        return Results.BadRequest(new { message = "Geçerli bir kaybolma tarihi girin." });

    listing.PetName = input.PetName.Trim();
    listing.PetType = input.PetType.Trim();
    listing.Breed = (input.Breed ?? string.Empty).Trim();
    listing.City = input.City.Trim();
    listing.District = (input.District ?? string.Empty).Trim();
    listing.Description = input.Description.Trim();
    listing.ContactInfo = input.ContactInfo.Trim();
    // Existing photo is preserved.
    listing.LostAtUtc = input.LostAtUtc.ToUniversalTime();

    await db.SaveChangesAsync();
    return Results.Ok(listing);
}).RequireAuthorization();

// Mark own listing as found.
app.MapPatch("/lost-pets/{id:int}/found", async (
    int id,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId = LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);
    if (userId is null)
        return Results.Unauthorized();

    var listing = await db.LostPetListings.FirstOrDefaultAsync(x => x.Id == id);
    if (listing is null)
        return Results.NotFound();
    if (listing.OwnerUserId != userId.Value)
        return Results.Forbid();

    listing.IsFound = true;
    await db.SaveChangesAsync();
    return Results.Ok(listing);
}).RequireAuthorization();

// Delete own listing.
app.MapDelete("/lost-pets/{id:int}", async (
    int id,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId = LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);
    if (userId is null)
        return Results.Unauthorized();

    var listing = await db.LostPetListings.FirstOrDefaultAsync(x => x.Id == id);
    if (listing is null)
        return Results.NotFound();
    if (listing.OwnerUserId != userId.Value)
        return Results.Forbid();

    db.LostPetListings.Remove(listing);
    await db.SaveChangesAsync();

    return Results.Ok(new { success = true });
}).RequireAuthorization();

// UPLOAD LOST PET PHOTO TO CLOUDINARY
app.MapPost("/lost-pets/{id:int}/photo/upload", async (
    int id,
    HttpRequest request,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId = LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var listing = await db.LostPetListings.FirstOrDefaultAsync(x => x.Id == id);

    if (listing is null)
        return Results.NotFound(new { message = "İlan bulunamadı." });

    if (listing.OwnerUserId != userId.Value)
        return Results.Forbid();

    if (!request.HasFormContentType)
        return Results.BadRequest(new { message = "Form-data bekleniyor." });

    var form = await request.ReadFormAsync();
    var file = form.Files.FirstOrDefault();

    if (file is null || file.Length == 0)
        return Results.BadRequest(new { message = "Fotoğraf bulunamadı." });

    const long maxPhotoBytes = 5 * 1024 * 1024;

    if (file.Length > maxPhotoBytes)
        return Results.BadRequest(new { message = "Fotoğraf en fazla 5 MB olabilir." });

    await using var stream = file.OpenReadStream();

    var header = new byte[12];
    var bytesRead = 0;

    while (bytesRead < header.Length)
    {
        var count = await stream.ReadAsync(
            header.AsMemory(bytesRead, header.Length - bytesRead));

        if (count == 0)
            break;

        bytesRead += count;
    }

    var isJpeg = bytesRead >= 3 &&
        header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;

    var isPng = bytesRead >= 8 &&
        header.AsSpan(0, 8).SequenceEqual(
            new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });

    var isWebp = bytesRead >= 12 &&
        header.AsSpan(0, 4).SequenceEqual("RIFF"u8) &&
        header.AsSpan(8, 4).SequenceEqual("WEBP"u8);

    if (!isJpeg && !isPng && !isWebp)
        return Results.BadRequest(new
        {
            message = "Yalnızca JPEG, PNG veya WebP fotoğrafları yüklenebilir."
        });

    stream.Position = 0;

    var cloudName = Environment.GetEnvironmentVariable("CLOUDINARY_CLOUD_NAME")?.Trim();
    var apiKey = Environment.GetEnvironmentVariable("CLOUDINARY_API_KEY")?.Trim();
    var apiSecret = Environment.GetEnvironmentVariable("CLOUDINARY_API_SECRET")?.Trim();

    if (string.IsNullOrWhiteSpace(cloudName) ||
        string.IsNullOrWhiteSpace(apiKey) ||
        string.IsNullOrWhiteSpace(apiSecret))
        return Results.BadRequest(new { message = "Cloudinary ayarları eksik." });

    var cloudinary = new Cloudinary(new Account(cloudName, apiKey, apiSecret));

    var uploadParams = new ImageUploadParams
    {
        File = new FileDescription(file.FileName, stream),
        Folder = "loyalanimal/lost-pets",
        PublicId = $"lost_pet_{id}_{DateTime.UtcNow.Ticks}",
        Overwrite = false
    };

    var uploadResult = await cloudinary.UploadAsync(uploadParams);

    if (uploadResult.Error != null || uploadResult.SecureUrl is null)
        return Results.BadRequest(new
        {
            message = uploadResult.Error?.Message ?? "Fotoğraf yüklenemedi."
        });

    listing.PhotoUrl = uploadResult.SecureUrl.ToString();

    await db.SaveChangesAsync();

    return Results.Ok(listing);
}).DisableAntiforgery().RequireAuthorization();

// USERS
app.MapGet("/users", async (AppDbContext db) =>
{
    var userEntities = await db.Users
        .AsNoTracking()
        .OrderByDescending(x => x.CreatedAtUtc)
        .ToListAsync();

    var users = userEntities.Select(ToDto).ToList();

    return Results.Ok(users);
}).RequireAuthorization();

// USER DETAIL
app.MapGet("/users/{id:int}", async (int id, AppDbContext db) =>
{
    var user = await db.Users
        .AsNoTracking()
        .FirstOrDefaultAsync(x => x.Id == id);

    if (user == null)
        return Results.NotFound(new { message = "Kullanıcı bulunamadı" });

    return Results.Ok(ToDto(user));
}).RequireAuthorization();



// UPDATE OWN PROFILE
app.MapPut("/users/{id:int}/profile", async (
    int id,
    UpdateProfileRequest request,
    AppDbContext db,
    ClaimsPrincipal principal) =>
{
    var authenticatedId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (authenticatedId != id)
        return Results.Forbid();

    var username = request.DisplayName?.Trim() ?? "";
    var city = request.City?.Trim() ?? "";
    var gender = request.Gender?.Trim() ?? "";

    if (username.Length < 2 || username.Length > 60 ||
        city.Length > 100 ||
        gender.Length > 30 ||
        request.Age < 18 || request.Age > 120)
        return Results.BadRequest(new { message = "Geçersiz profil bilgileri." });

    var user = await db.Users.FirstOrDefaultAsync(x => x.Id == id);
    if (user == null)
        return Results.NotFound();

    user.Username = username;
    user.City = city;
    user.Age = request.Age;
    user.Gender = gender;

    await db.SaveChangesAsync();

    return Results.Ok(ToDto(user));
}).RequireAuthorization();

// Direct photo URL updates are disabled; use /photo/upload instead.
app.MapPost("/users/{id:int}/photo", () => Results.NotFound());

// DISCOVER
app.MapGet("/users/discover/{userId:int}", async (
    int userId,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var authenticatedUserId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (authenticatedUserId is null)
        return Results.Unauthorized();

    if (authenticatedUserId.Value != userId)
        return Results.Forbid();

    if (userId <= 0)
    {
        return Results.BadRequest(new
        {
            message = "Geçersiz kullanıcı"
        });
    }

    // Giriş yapan kullanıcıyı bul
    var currentUser = await db.Users
        .AsNoTracking()
        .FirstOrDefaultAsync(x => x.Id == userId);

    if (currentUser == null)
    {
        return Results.NotFound(new
        {
            message = "Kullanıcı bulunamadı"
        });
    }

    var blockedIds = await db.UserBlocks.AsNoTracking()
        .Where(x => x.BlockerUserId == userId || x.BlockedUserId == userId)
        .Select(x => x.BlockerUserId == userId ? x.BlockedUserId : x.BlockerUserId)
        .Distinct().ToListAsync();

    // Daha önce swipe edilen kullanıcıları bul
    var swipedIds = await db.Swipes
        .AsNoTracking()
        .Where(x => x.FromUserId == userId)
        .Select(x => x.ToUserId)
        .Distinct()
        .ToListAsync();

    string myGender = (currentUser.Gender ?? "")
        .Trim()
        .ToLower();

    // Erkek -> kadın
    // Kadın -> erkek
    bool currentUserIsMale =
        myGender == "erkek" ||
        myGender == "male";

    bool currentUserIsFemale =
        myGender == "kadın" ||
        myGender == "kadin" ||
        myGender == "female";

    var candidates = await db.Users
        .AsNoTracking()
        .Where(x =>
            x.Id != userId &&
            !swipedIds.Contains(x.Id) &&
            !blockedIds.Contains(x.Id))
        .OrderByDescending(x => x.CreatedAtUtc)
        .ToListAsync();

    // Cinsiyet filtresi
    if (currentUserIsMale)
    {
        candidates = candidates
            .Where(x =>
            {
                string gender = (x.Gender ?? "")
                    .Trim()
                    .ToLower();

                return gender == "kadın" ||
                       gender == "kadin" ||
                       gender == "female";
            })
            .ToList();
    }
    else if (currentUserIsFemale)
    {
        candidates = candidates
            .Where(x =>
            {
                string gender = (x.Gender ?? "")
                    .Trim()
                    .ToLower();

                return gender == "erkek" ||
                       gender == "male";
            })
            .ToList();
    }

    var users = candidates
        .Select(ToDto)
        .ToList();

    return Results.Ok(users);
}).RequireAuthorization();

// SWIPE
app.MapPost("/swipes", async (
    SwipeRequest req,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var authenticatedUserId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (authenticatedUserId is null)
        return Results.Unauthorized();

    if (authenticatedUserId.Value != req.FromUserId)
        return Results.Forbid();

    if (req.FromUserId <= 0 || req.ToUserId <= 0)
        return Results.BadRequest(new { message = "Geçersiz kullanıcı" });

    if (req.FromUserId == req.ToUserId)
        return Results.BadRequest(new { message = "Kendini beğenemezsin" });

    if (await db.UserBlocks.AnyAsync(x =>
        (x.BlockerUserId == req.FromUserId && x.BlockedUserId == req.ToUserId) ||
        (x.BlockerUserId == req.ToUserId && x.BlockedUserId == req.FromUserId)))
        return Results.BadRequest(new { message = "Engellenen kullanıcıyla etkileşim kurulamaz" });

    var old = await db.Swipes.FirstOrDefaultAsync(x =>
        x.FromUserId == req.FromUserId &&
        x.ToUserId == req.ToUserId);

    if (old == null)
    {
        db.Swipes.Add(new Swipe
        {
            FromUserId = req.FromUserId,
            ToUserId = req.ToUserId,
            IsLike = req.IsLike,
            CreatedAtUtc = DateTime.UtcNow
        });
    }
    else
    {
        old.IsLike = req.IsLike;
        old.CreatedAtUtc = DateTime.UtcNow;
    }

    await db.SaveChangesAsync();

    if (!req.IsLike)
        return Results.Ok(new SwipeResponse { Matched = false });

    var mutual = await db.Swipes.AnyAsync(x =>
        x.FromUserId == req.ToUserId &&
        x.ToUserId == req.FromUserId &&
        x.IsLike);

    if (!mutual)
        return Results.Ok(new SwipeResponse { Matched = false });

    var u1 = Math.Min(req.FromUserId, req.ToUserId);
    var u2 = Math.Max(req.FromUserId, req.ToUserId);

    var matchExists = await db.Matches.AnyAsync(x =>
        x.User1Id == u1 &&
        x.User2Id == u2);

    if (!matchExists)
    {
        db.Matches.Add(new Match
        {
            User1Id = u1,
            User2Id = u2,
            CreatedAtUtc = DateTime.UtcNow
        });

        await db.SaveChangesAsync();
    }

    return Results.Ok(new SwipeResponse { Matched = true });
}).RequireAuthorization();

// MATCHES
app.MapGet("/matches/{userId:int}", async (
    int userId,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var authenticatedUserId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (authenticatedUserId is null)
        return Results.Unauthorized();

    if (authenticatedUserId.Value != userId)
        return Results.Forbid();

    // MATCHES BLOCK FILTER
    var blockedIds = await db.UserBlocks
        .AsNoTracking()
        .Where(x => x.BlockerUserId == userId ||
                    x.BlockedUserId == userId)
        .Select(x => x.BlockerUserId == userId
            ? x.BlockedUserId
            : x.BlockerUserId)
        .Distinct()
        .ToListAsync();

    var matches = await db.Matches
        .AsNoTracking()
        .Where(x => x.User1Id == userId || x.User2Id == userId)
        .ToListAsync();

    var ids = matches
        .Select(x => x.User1Id == userId ? x.User2Id : x.User1Id)
        .ToList();

    var users = await db.Users
        .AsNoTracking()
        .Where(x => ids.Contains(x.Id) && !blockedIds.Contains(x.Id))

        .ToListAsync();

    return Results.Ok(users.Select(ToDto).ToList());
}).RequireAuthorization();

// WHO LIKED ME
app.MapGet("/likes/me/{userId:int}", async (
    int userId,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal,
    LoyalAnimal.Server.Services.Payments.Subscriptions.StorePremiumAccess premiumAccess,
    CancellationToken ct) =>
{
    var authenticatedUserId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (authenticatedUserId is null)
        return Results.Unauthorized();

    if (authenticatedUserId.Value != userId)
        return Results.Forbid();

    if (!await premiumAccess.HasAccessAsync(
        principal, "Standard", ct))
        return Results.Forbid();


    // LIKES BLOCK FILTER
    var blockedIds = await db.UserBlocks
        .AsNoTracking()
        .Where(x => x.BlockerUserId == userId ||
                    x.BlockedUserId == userId)
        .Select(x => x.BlockerUserId == userId
            ? x.BlockedUserId
            : x.BlockerUserId)
        .Distinct()
        .ToListAsync();

    var likedMe = await db.Swipes
        .AsNoTracking()
        .Where(x => x.ToUserId == userId && x.IsLike)
        .Select(x => x.FromUserId)
        .Distinct()
        .ToListAsync();

    var matched = await db.Matches
        .AsNoTracking()
        .Where(x => x.User1Id == userId || x.User2Id == userId)
        .Select(x => x.User1Id == userId ? x.User2Id : x.User1Id)
        .ToListAsync();

    var users = await db.Users
        .AsNoTracking()
        .Where(x => likedMe.Contains(x.Id) &&
                    !matched.Contains(x.Id) &&
                    !blockedIds.Contains(x.Id))

        .ToListAsync();

    return Results.Ok(users.Select(ToDto).ToList());
}).RequireAuthorization();

// GET MESSAGES
app.MapGet("/messages/{u1:int}/{u2:int}", async (
    int u1,
    int u2,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal,
    LoyalAnimal.Server.Services.Payments.Subscriptions.StorePremiumAccess premiumAccess,
    CancellationToken ct) =>
{
    var authenticatedUserId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (authenticatedUserId is null)
        return Results.Unauthorized();

    if (authenticatedUserId.Value != u1 && authenticatedUserId.Value != u2)
        return Results.Forbid();

    if (!await premiumAccess.HasAccessAsync(
        principal, "Standard", ct))
        return Results.Forbid();


    // MESSAGE READ BLOCK CHECK
    var isBlocked = await db.UserBlocks.AnyAsync(x =>
        (x.BlockerUserId == u1 && x.BlockedUserId == u2) ||
        (x.BlockerUserId == u2 && x.BlockedUserId == u1));

    if (isBlocked)
        return Results.Forbid();

    var a = Math.Min(u1, u2);
    var b = Math.Max(u1, u2);

    var matched = await db.Matches.AnyAsync(x =>
        x.User1Id == a &&
        x.User2Id == b);

    if (!matched)
        return Results.BadRequest(new { message = "Match yok" });

    var msgs = await db.Messages
        .AsNoTracking()
        .Where(x =>
            (x.SenderUserId == u1 && x.ReceiverUserId == u2) ||
            (x.SenderUserId == u2 && x.ReceiverUserId == u1))
        .OrderBy(x => x.CreatedAtUtc)
        .Select(x => new MessageDto
        {
            Id = x.Id,
            SenderUserId = x.SenderUserId,
            ReceiverUserId = x.ReceiverUserId,
            Text = x.Text,
            CreatedAt = x.CreatedAtUtc
        })
        .ToListAsync();

    return Results.Ok(msgs);
}).RequireAuthorization();

// SEND MESSAGE
app.MapPost("/messages", async (
    SendMessageRequest req,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal,
    LoyalAnimal.Server.Services.Payments.Subscriptions.StorePremiumAccess premiumAccess,
    CancellationToken ct) =>
{
    var authenticatedUserId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (authenticatedUserId is null)
        return Results.Unauthorized();

    if (authenticatedUserId.Value != req.SenderUserId)
        return Results.Forbid();

    if (!await premiumAccess.HasAccessAsync(
        principal, "Standard", ct))
        return Results.Forbid();


    if (string.IsNullOrWhiteSpace(req.Text))
        return Results.BadRequest(new { message = "Mesaj boş" });

    // MESSAGE LENGTH VALIDATION
    if (req.Text.Trim().Length > 2000)
        return Results.BadRequest(new
        {
            message = "Mesaj en fazla 2000 karakter olabilir."
        });

    if (await db.UserBlocks.AnyAsync(x =>
        (x.BlockerUserId == req.SenderUserId && x.BlockedUserId == req.ReceiverUserId) ||
        (x.BlockerUserId == req.ReceiverUserId && x.BlockedUserId == req.SenderUserId)))
        return Results.BadRequest(new { message = "Engellenen kullanıcıyla mesajlaşılamaz" });

    var a = Math.Min(req.SenderUserId, req.ReceiverUserId);
    var b = Math.Max(req.SenderUserId, req.ReceiverUserId);

    var matched = await db.Matches.AnyAsync(x =>
        x.User1Id == a &&
        x.User2Id == b);

    if (!matched)
        return Results.BadRequest(new { message = "Match yok" });

    var msg = new Message
    {
        SenderUserId = req.SenderUserId,
        ReceiverUserId = req.ReceiverUserId,
        Text = req.Text.Trim(),
        CreatedAtUtc = DateTime.UtcNow
    };

    db.Messages.Add(msg);
    await db.SaveChangesAsync();

    return Results.Ok(new MessageDto
    {
        Id = msg.Id,
        SenderUserId = msg.SenderUserId,
        ReceiverUserId = msg.ReceiverUserId,
        Text = msg.Text,
        CreatedAt = msg.CreatedAtUtc
    });
}).RequireAuthorization();


// CLEAR DEFAULT PHOTOS
// REPORT USER
app.MapPost("/reports", async (
    UserReportRequest req,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var authenticatedUserId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (authenticatedUserId is null)
        return Results.Unauthorized();

    if (authenticatedUserId.Value != req.ReporterUserId)
        return Results.Forbid();

    if (req.ReporterUserId <= 0 || req.ReportedUserId <= 0 || req.ReporterUserId == req.ReportedUserId)
        return Results.BadRequest(new { message = "Geçersiz kullanıcı" });
    if (string.IsNullOrWhiteSpace(req.Reason))
        return Results.BadRequest(new { message = "Şikayet nedeni gerekli" });
    if (!await db.Users.AnyAsync(x => x.Id == req.ReporterUserId) || !await db.Users.AnyAsync(x => x.Id == req.ReportedUserId))
        return Results.NotFound(new { message = "Kullanıcı bulunamadı" });

    db.UserReports.Add(new UserReport {
        ReporterUserId = req.ReporterUserId,
        ReportedUserId = req.ReportedUserId,
        Reason = req.Reason.Trim(),
        Details = (req.Details ?? string.Empty).Trim(),
        CreatedAtUtc = DateTime.UtcNow
    });
    await db.SaveChangesAsync();
    return Results.Ok(new { success = true });
}).RequireAuthorization();

// BLOCK USER

// AUTHENTICATED BLOCKED USERS LIST
app.MapGet("/blocks/me", async (
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var blockedIds = await db.UserBlocks
        .AsNoTracking()
        .Where(x => x.BlockerUserId == userId.Value)
        .Select(x => x.BlockedUserId)
        .Distinct()
        .ToListAsync();

    var users = await db.Users
        .AsNoTracking()
        .Where(x => blockedIds.Contains(x.Id))
        .OrderBy(x => x.Id)
        .ToListAsync();

    return Results.Ok(users.Select(ToDto).ToList());
}).RequireAuthorization();

app.MapPost("/blocks", async (
    UserBlockRequest req,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var authenticatedUserId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (authenticatedUserId is null)
        return Results.Unauthorized();

    if (authenticatedUserId.Value != req.BlockerUserId)
        return Results.Forbid();

    if (req.BlockerUserId <= 0 || req.BlockedUserId <= 0 || req.BlockerUserId == req.BlockedUserId)
        return Results.BadRequest(new { message = "Geçersiz kullanıcı" });
    if (!await db.Users.AnyAsync(x => x.Id == req.BlockerUserId) || !await db.Users.AnyAsync(x => x.Id == req.BlockedUserId))
        return Results.NotFound(new { message = "Kullanıcı bulunamadı" });

    if (!await db.UserBlocks.AnyAsync(x => x.BlockerUserId == req.BlockerUserId && x.BlockedUserId == req.BlockedUserId))
        db.UserBlocks.Add(new UserBlock { BlockerUserId = req.BlockerUserId, BlockedUserId = req.BlockedUserId, CreatedAtUtc = DateTime.UtcNow });

    db.Matches.RemoveRange(db.Matches.Where(x =>
        (x.User1Id == req.BlockerUserId && x.User2Id == req.BlockedUserId) ||
        (x.User1Id == req.BlockedUserId && x.User2Id == req.BlockerUserId)));
    await db.SaveChangesAsync();
    return Results.Ok(new { success = true });
}).RequireAuthorization();

app.MapDelete("/blocks/{blockerUserId:int}/{blockedUserId:int}", async (
    int blockerUserId,
    int blockedUserId,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var authenticatedUserId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (authenticatedUserId is null)
        return Results.Unauthorized();

    if (authenticatedUserId.Value != blockerUserId)
        return Results.Forbid();

    var rows = await db.UserBlocks.Where(x => x.BlockerUserId == blockerUserId && x.BlockedUserId == blockedUserId).ToListAsync();
    db.UserBlocks.RemoveRange(rows);
    await db.SaveChangesAsync();
    return Results.Ok(new { success = true });
}).RequireAuthorization();

// DELETE ACCOUNT AND RELATED USER DATA
app.MapDelete("/users/{id:int}", async (
    int id,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var authenticatedUserId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (authenticatedUserId is null)
        return Results.Unauthorized();

    if (authenticatedUserId.Value != id)
        return Results.Forbid();

    var user = await db.Users.FirstOrDefaultAsync(x => x.Id == id);
    if (user == null) return Results.NotFound(new { message = "Kullanıcı bulunamadı" });


    await using var accountDeletionTransaction =
        await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable);

    var sitterImagePrefixes =
        await LoyalAnimal.Server.Data
            .PetSitterAccountCleanup.PrepareAsync(db, id);

    // Collect owned Cloudinary image identifiers before deleting database records.
    var lostPetImageIds = await db.LostPetListings
        .Where(x => x.OwnerUserId == id)
        .Select(x => x.Id)
        .ToListAsync();

    var productImageIds = await db.Products
        .Where(x => db.Shops
            .Any(s => s.OwnerUserId == id && s.Id == x.ShopId))
        .Select(x => x.Id)
        .ToListAsync();

    // Remove contact requests sent or received by this user.
    db.PetContactRequests.RemoveRange(
        db.PetContactRequests.Where(x =>
            x.RequesterUserId == id || x.OwnerUserId == id));

    // Remove the user's cart items and items for products in owned shops.
    var ownedProductIds = db.Products
        .Where(p => db.Shops.Any(s =>
            s.OwnerUserId == id && s.Id == p.ShopId))
        .Select(p => p.Id);

    db.CartItems.RemoveRange(
        db.CartItems.Where(c =>
            c.UserId == id || ownedProductIds.Contains(c.ProductId)));

    // Remove products belonging to this user's shops before removing shops.
    var ownedShopIds = db.Shops
        .Where(x => x.OwnerUserId == id)
        .Select(x => x.Id);

    db.Products.RemoveRange(
        db.Products.Where(x => ownedShopIds.Contains(x.ShopId)));

    db.Shops.RemoveRange(db.Shops.Where(x => x.OwnerUserId == id));
    db.VetClinics.RemoveRange(db.VetClinics.Where(x => x.OwnerUserId == id));

    db.Messages.RemoveRange(db.Messages.Where(x => x.SenderUserId == id || x.ReceiverUserId == id));
    db.Matches.RemoveRange(db.Matches.Where(x => x.User1Id == id || x.User2Id == id));
    db.Swipes.RemoveRange(db.Swipes.Where(x => x.FromUserId == id || x.ToUserId == id));

    // Remove private weight measurements before deleting pets and users.
    // PET AI HISTORY ACCOUNT CLEANUP
    db.PetAiAnalysisHistories.RemoveRange(
        await db.PetAiAnalysisHistories
            .Where(x => x.OwnerUserId == id)
            .ToListAsync());

    db.PetWeightMeasurements.RemoveRange(
        await db.PetWeightMeasurements
            .Where(x =>
                x.OwnerUserId == id ||
                db.Pets.Any(p =>
                    p.Id == x.PetId &&
                    p.OwnerUserId == id))
            .ToListAsync());

    db.Pets.RemoveRange(db.Pets.Where(x => x.OwnerUserId == id));
    db.LostPetListings.RemoveRange(db.LostPetListings.Where(x => x.OwnerUserId == id));
    db.UserBlocks.RemoveRange(db.UserBlocks.Where(x => x.BlockerUserId == id || x.BlockedUserId == id));
    db.UserReports.RemoveRange(db.UserReports.Where(x => x.ReporterUserId == id || x.ReportedUserId == id));
    // Clean up profile photos, lost-pet photos and product photos.
    var imagePrefixes = new List<string>
    {
        $"loyalanimal/users/user_{id}_"
    };

    imagePrefixes.AddRange(lostPetImageIds.Select(
        imageId => $"loyalanimal/lost-pets/lost_pet_{imageId}_"));

    imagePrefixes.AddRange(productImageIds.Select(
        imageId => $"loyalanimal/products/product_{imageId}_"));

    // Save image cleanup tasks in the same database operation as account deletion.
    imagePrefixes.AddRange(sitterImagePrefixes);

    foreach (var prefix in imagePrefixes.Distinct())
    {
        db.CloudinaryDeletionJobs.Add(new CloudinaryDeletionJob
        {
            PublicIdPrefix = prefix,
            CreatedAtUtc = DateTime.UtcNow,
            NextAttemptAtUtc = DateTime.UtcNow
        });
    }

    db.Users.Remove(user);
    await db.SaveChangesAsync();

    await accountDeletionTransaction.CommitAsync();

    return Results.Ok(new { success = true });
}).RequireAuthorization();

// Yönetici yetkilendirmesi tamamlanana kadar bu endpoint devre dışı.
app.MapPost("/admin/clear-default-photos", () =>
    Results.StatusCode(StatusCodes.Status404NotFound));

// UPLOAD USER PHOTO TO CLOUDINARY
app.MapPost("/users/{id:int}/photo/upload", async (
    int id,
    HttpRequest request,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var authenticatedUserId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (authenticatedUserId is null)
        return Results.Unauthorized();

    if (authenticatedUserId.Value != id)
        return Results.Forbid();

    var user = await db.Users.FirstOrDefaultAsync(x => x.Id == id);

    if (user == null)
        return Results.NotFound(new { message = "Kullanıcı bulunamadı" });

    if (!request.HasFormContentType)
        return Results.BadRequest(new { message = "Form-data bekleniyor" });

    var form = await request.ReadFormAsync();
    var file = form.Files.FirstOrDefault();

    if (file == null || file.Length == 0)
        return Results.BadRequest(new { message = "Dosya bulunamadı" });

    const long maxPhotoBytes = 5 * 1024 * 1024;
    if (file.Length > maxPhotoBytes)
        return Results.BadRequest(new { message = "Fotoğraf en fazla 5 MB olabilir." });

    await using var stream = file.OpenReadStream();

    var header = new byte[12];
    var bytesRead = 0;
    while (bytesRead < header.Length)
    {
        var count = await stream.ReadAsync(
            header.AsMemory(bytesRead, header.Length - bytesRead));
        if (count == 0)
            break;
        bytesRead += count;
    }

    var isJpeg = bytesRead >= 3 &&
        header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;

    var isPng = bytesRead >= 8 &&
        header.AsSpan(0, 8).SequenceEqual(
            new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });

    var isWebp = bytesRead >= 12 &&
        header.AsSpan(0, 4).SequenceEqual("RIFF"u8) &&
        header.AsSpan(8, 4).SequenceEqual("WEBP"u8);

    if (!isJpeg && !isPng && !isWebp)
        return Results.BadRequest(new
        {
            message = "Yalnızca JPEG, PNG veya WebP fotoğrafları yüklenebilir."
        });

    stream.Position = 0;

    var cloudName = Environment.GetEnvironmentVariable("CLOUDINARY_CLOUD_NAME")?.Trim();
    var apiKey = Environment.GetEnvironmentVariable("CLOUDINARY_API_KEY")?.Trim();
    var apiSecret = Environment.GetEnvironmentVariable("CLOUDINARY_API_SECRET")?.Trim();

    if (string.IsNullOrWhiteSpace(cloudName) ||
        string.IsNullOrWhiteSpace(apiKey) ||
        string.IsNullOrWhiteSpace(apiSecret))
    {
        return Results.BadRequest(new { message = "Cloudinary ayarları eksik" });
    }

    var account = new Account(cloudName, apiKey, apiSecret);
    var cloudinary = new Cloudinary(account);

    var uploadParams = new ImageUploadParams
    {
        File = new FileDescription(file.FileName, stream),
        Folder = "loyalanimal/users",
        PublicId = $"user_{id}_{DateTime.UtcNow.Ticks}",
        Overwrite = true
    };

    var uploadResult = await cloudinary.UploadAsync(uploadParams);

    if (uploadResult.Error != null)
        return Results.BadRequest(new { message = uploadResult.Error.Message });

    user.PhotoUrl = uploadResult.SecureUrl.ToString();
    await db.SaveChangesAsync();

    return Results.Ok(ToDto(user));
}).RequireAuthorization();


// ======================================================
// PETSHOP / PRODUCT API
// ======================================================

// Herkes onaylı ve aktif petshopları görebilir.
app.MapGet("/shops", async (AppDbContext db) =>
{
    var shops = await db.Shops
        .AsNoTracking()
        .Where(s => s.IsApproved && s.IsActive)
        .OrderBy(s => s.Name)
        .ToListAsync();

    return Results.Ok(shops);
});


// Giriş yapan kullanıcı kendi petshop kaydını görebilir.
app.MapGet("/shops/mine", async (
    ClaimsPrincipal principal,
    AppDbContext db) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var shop = await db.Shops
        .AsNoTracking()
        .FirstOrDefaultAsync(s => s.OwnerUserId == userId.Value);

    return shop is null
        ? Results.NotFound(new { message = "Petshop bulunamadı." })
        : Results.Ok(shop);
}).RequireAuthorization();


// Kullanıcı petshop kaydı oluşturur.
// İlk oluşturulduğunda SEN onaylayana kadar IsApproved=false.
app.MapPost("/shops", async (
    CreateShopRequest req,
    ClaimsPrincipal principal,
    AppDbContext db) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    if (string.IsNullOrWhiteSpace(req.Name) ||
        string.IsNullOrWhiteSpace(req.City))
    {
        return Results.BadRequest(new
        {
            message = "Petshop adı ve şehir zorunludur."
        });
    }

    var alreadyExists =
        await db.Shops.AnyAsync(s => s.OwnerUserId == userId.Value);

    if (alreadyExists)
    {
        return Results.Conflict(new
        {
            message = "Bu hesaba ait petshop zaten mevcut."
        });
    }

    var shop = new Shop
    {
        OwnerUserId = userId.Value,
        Name = req.Name.Trim(),
        Description = req.Description?.Trim() ?? "",
        City = req.City.Trim(),
        LogoUrl = req.LogoUrl?.Trim() ?? "",
        IsApproved = false,
        IsActive = true,
        CreatedAtUtc = DateTime.UtcNow
    };

    db.Shops.Add(shop);
    await db.SaveChangesAsync();

    return Results.Ok(new
    {
        message = "Petshop oluşturuldu. Yönetici onayı bekleniyor.",
        shop
    });
}).RequireAuthorization();


// Bir petshopun ürünlerini getir.




// PETSHOP ORDER CREATE API
app.MapPost("/orders", async (
    CreateOrderRequest request,
    ClaimsPrincipal principal,
    AppDbContext db) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    if (request is null ||
        string.IsNullOrWhiteSpace(request.ShippingFullName) ||
        string.IsNullOrWhiteSpace(request.ShippingPhone) ||
        string.IsNullOrWhiteSpace(request.ShippingAddress) ||
        string.IsNullOrWhiteSpace(request.ShippingCity) ||
        string.IsNullOrWhiteSpace(request.ShippingDistrict))
    {
        return Results.BadRequest(new
        {
            message = "Teslimat bilgilerinin tamamı zorunludur."
        });
    }

    var cartItems = await db.CartItems
        .AsNoTracking()
        .Where(c => c.UserId == userId.Value)
        .ToListAsync();

    if (cartItems.Count == 0)
    {
        return Results.BadRequest(new
        {
            message = "Sepetiniz boş."
        });
    }

    // ORDER PRODUCT VALIDATION
    var productIds = cartItems
        .Select(c => c.ProductId)
        .Distinct()
        .ToList();

    var products = await db.Products
        .AsNoTracking()
        .Where(p => productIds.Contains(p.Id))
        .ToListAsync();

    var shopIds = products
        .Select(p => p.ShopId)
        .Distinct()
        .ToList();

    var shops = await db.Shops
        .AsNoTracking()
        .Where(s => shopIds.Contains(s.Id))
        .ToListAsync();

    foreach (var item in cartItems)
    {
        var product = products.FirstOrDefault(p => p.Id == item.ProductId);

        if (product is null ||
            !product.IsActive ||
            !product.IsApproved ||
            product.Price < 0 ||
            item.Quantity <= 0)
        {
            return Results.BadRequest(new
            {
                message = "Sepetinizde satışa uygun olmayan ürün var."
            });
        }

        var shop = shops.FirstOrDefault(s => s.Id == product.ShopId);

        if (shop is null || !shop.IsActive || !shop.IsApproved)
        {
            return Results.BadRequest(new
            {
                message = "Sepetinizde satışa kapalı mağazanın ürünü var."
            });
        }

        if (product.Stock < item.Quantity)
        {
            return Results.BadRequest(new
            {
                message = "Sepetinizde yeterli stoğu olmayan ürün var.",
                productId = product.Id
            });
        }
    }

    // ORDER TOTAL CALCULATION
    decimal totalAmount;

    try
    {
        totalAmount = cartItems.Sum(item =>
        {
            var product = products.First(p => p.Id == item.ProductId);

            return checked(product.Price * item.Quantity);
        });
    }
    catch (OverflowException)
    {
        return Results.BadRequest(new
        {
            message = "Sipariş tutarı hesaplanamadı."
        });
    }

    if (totalAmount <= 0 || totalAmount > 9999999999.99m)
    {
        return Results.BadRequest(new
        {
            message = "Sipariş tutarı geçersiz."
        });
    }


    // SIPARIS_SERIALIZATION_GUARD
    try
    {
        // ORDER TRANSACTION
        await using var transaction = await db.Database
            .BeginTransactionAsync(IsolationLevel.Serializable);

        var currentCart = await db.CartItems
            .Where(c => c.UserId == userId.Value)
            .ToListAsync();

        if (currentCart.Count == 0)
            return Results.BadRequest(new { message = "Sepetiniz boş." });

        var productIdsInCart = currentCart.Select(c => c.ProductId).Distinct().ToList();

        var currentProducts = await db.Products
            .Where(p => productIdsInCart.Contains(p.Id))
            .ToListAsync();

        var shopIdsInCart = currentProducts.Select(p => p.ShopId).Distinct().ToList();

        var currentShops = await db.Shops
            .Where(s => shopIdsInCart.Contains(s.Id))
            .ToListAsync();

        decimal finalTotal = 0m;
        var orderLines = new List<OrderItem>();

        foreach (var item in currentCart)
        {
            var product = currentProducts.FirstOrDefault(p => p.Id == item.ProductId);
            if (product is null || !product.IsActive || !product.IsApproved ||
                product.Price < 0 || item.Quantity <= 0 ||
                product.Stock < item.Quantity)
                return Results.BadRequest(new { message = "Ürün veya stok bilgisi değişti." });

            var shop = currentShops.FirstOrDefault(s => s.Id == product.ShopId);
            if (shop is null || !shop.IsActive || !shop.IsApproved)
                return Results.BadRequest(new { message = "Mağaza satışa uygun değil." });

            decimal lineTotal;
            try
            {
                lineTotal = checked(product.Price * item.Quantity);
                finalTotal = checked(finalTotal + lineTotal);
            }
            catch (OverflowException)
            {
                return Results.BadRequest(new { message = "Sipariş tutarı geçersiz." });
            }

            product.Stock -= item.Quantity;

            orderLines.Add(new OrderItem
            {
                ProductId = product.Id,
                ShopId = product.ShopId,
                ProductName = product.Name,
                Quantity = item.Quantity,
                UnitPrice = product.Price,
                TotalPrice = lineTotal
            });
        }

        if (finalTotal <= 0 || finalTotal > 9999999999.99m)
            return Results.BadRequest(new { message = "Sipariş tutarı geçersiz." });

        var order = new Order
        {
            UserId = userId.Value,
            TotalAmount = finalTotal,
            Status = "Pending",
            PaymentStatus = "Unpaid",
            ShippingFullName = request.ShippingFullName.Trim(),
            ShippingPhone = request.ShippingPhone.Trim(),
            ShippingAddress = request.ShippingAddress.Trim(),
            ShippingCity = request.ShippingCity.Trim(),
            ShippingDistrict = request.ShippingDistrict.Trim(),
            CreatedAtUtc = DateTime.UtcNow
        };

        db.Orders.Add(order);
        await db.SaveChangesAsync();

        foreach (var line in orderLines)
            line.OrderId = order.Id;

        db.OrderItems.AddRange(orderLines);
        db.CartItems.RemoveRange(currentCart);

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return Results.Ok(new
        {
            orderId = order.Id,
            totalAmount = order.TotalAmount,
            status = order.Status,
            paymentStatus = order.PaymentStatus,
            itemCount = orderLines.Count
        });
    }
    catch (Npgsql.PostgresException ex) when (ex.SqlState == "40001" || ex.SqlState == "40P01")
    {
        return Results.Conflict(new
        {
            message = "Sipariş sırasında stok işlemi çakıştı. Lütfen tekrar deneyin."
        });
    }
    catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException)
    {
        return Results.Conflict(new
        {
            message = "Ürün bilgileri değişti. Lütfen sepetinizi kontrol edip tekrar deneyin."
        });
    }

}).RequireAuthorization();

// PETSHOP SELLER FULFILLMENT UPDATE API
app.MapPatch("/shops/{shopId:int}/orders/{orderId:int}/fulfillment", async (
    int shopId,
    int orderId,
    UpdateShopOrderFulfillmentRequest request,
    ClaimsPrincipal principal,
    AppDbContext db) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    if (request is null)
        return Results.BadRequest(new { message = "İstek geçersiz." });

    var nextStatus = request.Status?.Trim();

    if (nextStatus is not ("Preparing" or "Shipped" or "Delivered"))
        return Results.BadRequest(new { message = "Geçersiz sipariş durumu." });

    var trackingNumber = request.TrackingNumber?.Trim() ?? "";

    if (trackingNumber.Length > 100)
        return Results.BadRequest(new { message = "Takip numarası çok uzun." });

    if (nextStatus == "Shipped" && string.IsNullOrWhiteSpace(trackingNumber))
        return Results.BadRequest(new { message = "Kargo takip numarası zorunludur." });


    // PAYTR FULFILLMENT TRANSACTION

    await using var fulfillmentTransaction =
        await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable);

    var ownsShop = await db.Shops.AsNoTracking()
        .AnyAsync(s => s.Id == shopId && s.OwnerUserId == userId.Value);

    if (!ownsShop)
        return Results.NotFound(new { message = "Mağaza bulunamadı." });

    var hasItems = await db.OrderItems.AsNoTracking()
        .AnyAsync(i => i.OrderId == orderId && i.ShopId == shopId);

    if (!hasItems)
        return Results.NotFound(new { message = "Sipariş bulunamadı." });

    var order = await db.Orders.AsNoTracking()
        .FirstOrDefaultAsync(o => o.Id == orderId);

    if (order is null)
        return Results.NotFound(new { message = "Sipariş bulunamadı." });


    // PAYTR PAID ORDER GUARD

    if (order.PaymentStatus != "Paid")
        return Results.Conflict(new
        {
            message = "Odeme tamamlanmadan siparis gonderilemez."
        });

    if (order.Status != "Pending")
        return Results.Conflict(new { message = "Sipariş genel durumu uygun değil." });

    // Atomic conditional updates prevent invalid concurrent transitions.
    // INSERT is safe because OrderId + ShopId has a unique constraint.
    await db.Database.ExecuteSqlInterpolatedAsync($"""
        INSERT INTO "ShopOrderFulfillments"
            ("OrderId", "ShopId", "Status", "TrackingNumber", "UpdatedAtUtc")
        VALUES ({orderId}, {shopId}, 'Pending', '', {DateTime.UtcNow})
        ON CONFLICT ("OrderId", "ShopId") DO NOTHING
        """);

    var expectedStatus = nextStatus switch
    {
        "Preparing" => "Pending",
        "Shipped" => "Preparing",
        "Delivered" => "Shipped",
        _ => ""
    };

    var current = await db.ShopOrderFulfillments.AsNoTracking()
        .FirstOrDefaultAsync(f => f.OrderId == orderId && f.ShopId == shopId);

    if (current is null)
        return Results.Problem("Sipariş yönetim kaydı oluşturulamadı.");

    var newTrackingNumber = nextStatus == "Shipped"
        ? trackingNumber
        : current.TrackingNumber;

    var affected = await db.ShopOrderFulfillments
        .Where(f => f.OrderId == orderId &&
                    f.ShopId == shopId &&
                    f.Status == expectedStatus &&
                    db.Orders.Any(o =>
                        o.Id == orderId &&
                        o.Status == "Pending" &&
                        o.PaymentStatus == "Paid"))
        .ExecuteUpdateAsync(setters => setters
            .SetProperty(f => f.Status, nextStatus)
            .SetProperty(f => f.TrackingNumber, newTrackingNumber)
            .SetProperty(f => f.UpdatedAtUtc, DateTime.UtcNow));

    if (affected == 0)
        return Results.Conflict(new
        {
            message = "Geçersiz durum geçişi veya sipariş zaten güncellendi."
        });

    await fulfillmentTransaction.CommitAsync();

    return Results.Ok(new
    {
        orderId,
        shopId,
        status = nextStatus,
        trackingNumber = newTrackingNumber
    });
}).RequireAuthorization();

// PETSHOP SELLER ORDERS API
app.MapGet("/shops/{shopId:int}/orders", async (
    int shopId,
    ClaimsPrincipal principal,
    AppDbContext db) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var shop = await db.Shops
        .AsNoTracking()
        .FirstOrDefaultAsync(s =>
            s.Id == shopId &&
            s.OwnerUserId == userId.Value);

    if (shop is null)
        return Results.NotFound(new { message = "Mağaza bulunamadı." });

    var items = await db.OrderItems
        .AsNoTracking()
        .Where(i => i.ShopId == shopId)
        .OrderByDescending(i => i.OrderId)
        .Select(i => new
        {
            i.OrderId,
            i.ProductId,
            i.ProductName,
            i.Quantity,
            i.UnitPrice,
            i.TotalPrice
        })
        .ToListAsync();

    var orderIds = items.Select(i => i.OrderId).Distinct().ToList();

    var orders = await db.Orders
        .AsNoTracking()
        .Where(o => orderIds.Contains(o.Id))
        .OrderByDescending(o => o.CreatedAtUtc)
        .ThenByDescending(o => o.Id)
        .Select(o => new
        {
            o.Id,
            o.Status,
            o.PaymentStatus,
            o.CreatedAtUtc
        })
        .ToListAsync();

    var result = orders.Select(o => new
    {
        orderId = o.Id,
        status = o.Status,
        paymentStatus = o.PaymentStatus,
        createdAtUtc = o.CreatedAtUtc,
        items = items
            .Where(i => i.OrderId == o.Id)
            .Select(i => new
            {
                productId = i.ProductId,
                productName = i.ProductName,
                quantity = i.Quantity,
                unitPrice = i.UnitPrice,
                totalPrice = i.TotalPrice
            })
            .ToList(),
        shopTotal = items
            .Where(i => i.OrderId == o.Id)
            .Sum(i => i.TotalPrice)
    });

    return Results.Ok(result);
}).RequireAuthorization();

// PETSHOP ORDER HISTORY API
app.MapGet("/orders", async (
    ClaimsPrincipal principal,
    AppDbContext db) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var orders = await db.Orders
        .AsNoTracking()
        .Where(o => o.UserId == userId.Value)
        .OrderByDescending(o => o.CreatedAtUtc)
        .ThenByDescending(o => o.Id)
        .Select(o => new
        {
            orderId = o.Id,
            totalAmount = o.TotalAmount,
            status = o.Status,
            paymentStatus = o.PaymentStatus,
            createdAtUtc = o.CreatedAtUtc
        })
        .ToListAsync();

    var orderIds = orders.Select(o => o.orderId).ToList();

    var items = await db.OrderItems
        .AsNoTracking()
        .Where(i => orderIds.Contains(i.OrderId))
        .OrderBy(i => i.Id)
        .Select(i => new
        {
            i.OrderId,
            i.ProductId,
            i.ShopId,
            i.ProductName,
            i.Quantity,
            i.UnitPrice,
            i.TotalPrice
        })
        .ToListAsync();

    var result = orders.Select(o => new
    {
        o.orderId,
        o.totalAmount,
        o.status,
        o.paymentStatus,
        o.createdAtUtc,
        items = items
            .Where(i => i.OrderId == o.orderId)
            .Select(i => new
            {
                productId = i.ProductId,
                shopId = i.ShopId,
                productName = i.ProductName,
                quantity = i.Quantity,
                unitPrice = i.UnitPrice,
                totalPrice = i.TotalPrice
            })
            .ToList()
    });

    return Results.Ok(result);
}).RequireAuthorization();

// PETSHOP CART DELETE API
app.MapDelete("/cart/items/{cartItemId:int}", async (
    int cartItemId,
    ClaimsPrincipal principal,
    AppDbContext db) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var cartItem = await db.CartItems
        .FirstOrDefaultAsync(c =>
            c.Id == cartItemId &&
            c.UserId == userId.Value);

    if (cartItem is null)
        return Results.NotFound(new
        {
            message = "Sepet ürünü bulunamadı."
        });

    db.CartItems.Remove(cartItem);

    await db.SaveChangesAsync();

    return Results.Ok(new
    {
        message = "Ürün sepetten kaldırıldı.",
        cartItemId
    });
}).RequireAuthorization();

// PETSHOP CART QUANTITY UPDATE API
app.MapPut("/cart/items/{cartItemId:int}/quantity/{quantity:int}", async (
    int cartItemId,
    int quantity,
    ClaimsPrincipal principal,
    AppDbContext db) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    if (quantity < 1)
        return Results.BadRequest(new
        {
            message = "Ürün miktarı en az 1 olmalıdır."
        });

    var cartItem = await db.CartItems
        .FirstOrDefaultAsync(c =>
            c.Id == cartItemId &&
            c.UserId == userId.Value);

    if (cartItem is null)
        return Results.NotFound(new
        {
            message = "Sepet ürünü bulunamadı."
        });

    var product = await db.Products
        .AsNoTracking()
        .FirstOrDefaultAsync(p => p.Id == cartItem.ProductId);

    if (product is null || !product.IsActive || !product.IsApproved)
        return Results.BadRequest(new
        {
            message = "Ürün satışa uygun değil."
        });

    var shopAvailable = await db.Shops
        .AsNoTracking()
        .AnyAsync(s =>
            s.Id == product.ShopId &&
            s.IsActive &&
            s.IsApproved);

    if (!shopAvailable)
        return Results.BadRequest(new
        {
            message = "Mağaza satışa açık değil."
        });

    if (quantity > product.Stock)
        return Results.BadRequest(new
        {
            message = "İstenen miktar stoktan fazla."
        });

    cartItem.Quantity = quantity;

    await db.SaveChangesAsync();

    return Results.Ok(new
    {
        message = "Sepet miktarı güncellendi.",
        cartItem.Id,
        cartItem.ProductId,
        cartItem.Quantity
    });
}).RequireAuthorization();

// PETSHOP CART LIST API
app.MapGet("/cart", async (
    ClaimsPrincipal principal,
    AppDbContext db) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var cartItems = await (
        from cart in db.CartItems.AsNoTracking()
        join product in db.Products.AsNoTracking()
            on cart.ProductId equals product.Id
        join shop in db.Shops.AsNoTracking()
            on product.ShopId equals shop.Id
        where cart.UserId == userId.Value
        orderby cart.CreatedAtUtc descending
        select new
        {
            cart.Id,
            cart.ProductId,
            cart.Quantity,
            cart.CreatedAtUtc,
            ProductName = product.Name,
            ProductImageUrl = product.ImageUrl,
            ShopId = shop.Id,
            ShopName = shop.Name,
            UnitPrice = product.Price,
            TotalPrice = product.Price * cart.Quantity,
            Available = product.IsActive &&
                        product.IsApproved &&
                        shop.IsActive &&
                        shop.IsApproved &&
                        product.Stock >= cart.Quantity
        }
    ).ToListAsync();

    return Results.Ok(new
    {
        Items = cartItems,
        TotalAmount = cartItems
            .Where(x => x.Available)
            .Sum(x => x.TotalPrice),
        ItemCount = cartItems.Sum(x => x.Quantity)
    });
}).RequireAuthorization();

// PETSHOP CART ADD API
app.MapPost("/cart/items/{productId:int}", async (
    int productId,
    ClaimsPrincipal principal,
    AppDbContext db) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var product = await db.Products
        .FirstOrDefaultAsync(p => p.Id == productId);

    if (product is null || !product.IsActive || !product.IsApproved)
        return Results.NotFound(new { message = "Ürün bulunamadı veya satışa kapalı." });

    var shop = await db.Shops
        .AsNoTracking()
        .FirstOrDefaultAsync(s =>
            s.Id == product.ShopId &&
            s.IsApproved &&
            s.IsActive);

    if (shop is null)
        return Results.BadRequest(new { message = "Mağaza satışa açık değil." });

    if (product.Stock <= 0)
        return Results.BadRequest(new { message = "Ürün stokta yok." });

    var cartItem = await db.CartItems
        .FirstOrDefaultAsync(c =>
            c.UserId == userId.Value &&
            c.ProductId == productId);

    if (cartItem is null)
    {
        cartItem = new CartItem
        {
            UserId = userId.Value,
            ProductId = productId,
            Quantity = 1,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.CartItems.Add(cartItem);
    }
    else
    {
        if (cartItem.Quantity >= product.Stock)
            return Results.BadRequest(new { message = "Yeterli stok yok." });

        cartItem.Quantity++;
    }

    await db.SaveChangesAsync();

    return Results.Ok(new
    {
        message = "Ürün sepete eklendi.",
        cartItem
    });
}).RequireAuthorization();

app.MapGet("/shops/{shopId:int}/products", async (
    int shopId,
    AppDbContext db) =>
{
    var shop = await db.Shops
        .AsNoTracking()
        .FirstOrDefaultAsync(s =>
            s.Id == shopId &&
            s.IsApproved &&
            s.IsActive);

    if (shop is null)
        return Results.NotFound(new { message = "Petshop bulunamadı." });

    var products = await db.Products
        .AsNoTracking()
        .Where(p => p.ShopId == shopId && p.IsActive && p.IsApproved)
        .OrderByDescending(p => p.CreatedAtUtc)
        .ToListAsync();

    return Results.Ok(products);
});


// Petshop sahibi kendi ürününü ekler.
app.MapPost("/shops/{shopId:int}/products", async (
    int shopId,
    CreateProductRequest req,
    ClaimsPrincipal principal,
    AppDbContext db) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var shop = await db.Shops.FirstOrDefaultAsync(s =>
        s.Id == shopId &&
        s.OwnerUserId == userId.Value &&
        s.IsActive);

    if (shop is null)
    {
        return Results.NotFound(new
        {
            message = "Bu petshop üzerinde yetkiniz yok."
        });
    }

    if (!shop.IsApproved)
    {
        return Results.Json(
            new { message = "Petshop henüz yönetici tarafından onaylanmadı." },
            statusCode: StatusCodes.Status403Forbidden);
    }

    if (string.IsNullOrWhiteSpace(req.Name))
        return Results.BadRequest(new { message = "Ürün adı zorunludur." });

    if (req.Price <= 0)
        return Results.BadRequest(new { message = "Fiyat 0'dan büyük olmalıdır." });

    if (req.Stock < 0)
        return Results.BadRequest(new { message = "Stok negatif olamaz." });

    var product = new Product
    {
        ShopId = shop.Id,
        Name = req.Name.Trim(),
        Description = req.Description?.Trim() ?? "",
        Category = req.Category?.Trim() ?? "",
        Price = req.Price,
        Stock = req.Stock,
        ImageUrl = req.ImageUrl?.Trim() ?? "",
        IsApproved = false,
        IsActive = true,
        CreatedAtUtc = DateTime.UtcNow
    };

    db.Products.Add(product);
    await db.SaveChangesAsync();

    return Results.Ok(product);
}).RequireAuthorization();


// Petshop sahibi kendi ürününü düzenler.
app.MapPut("/products/{productId:int}", async (
    int productId,
    UpdateProductRequest req,
    ClaimsPrincipal principal,
    AppDbContext db) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var product = await db.Products
        .FirstOrDefaultAsync(p => p.Id == productId);

    if (product is null)
        return Results.NotFound(new { message = "Ürün bulunamadı." });

    var shop = await db.Shops.FirstOrDefaultAsync(s =>
        s.Id == product.ShopId &&
        s.OwnerUserId == userId.Value &&
        s.IsApproved &&
        s.IsActive);

    if (shop is null)
        return Results.Json(
            new { message = "Bu ürünü düzenleme yetkiniz yok." },
            statusCode: StatusCodes.Status403Forbidden);

    if (string.IsNullOrWhiteSpace(req.Name))
        return Results.BadRequest(new { message = "Ürün adı zorunludur." });

    if (req.Price <= 0)
        return Results.BadRequest(new { message = "Geçerli fiyat girin." });

    if (req.Stock < 0)
        return Results.BadRequest(new { message = "Stok negatif olamaz." });

    product.Name = req.Name.Trim();
    product.Description = req.Description?.Trim() ?? "";
    product.Category = req.Category?.Trim() ?? "";
    product.Price = req.Price;
    product.Stock = req.Stock;

    if (!string.IsNullOrWhiteSpace(req.ImageUrl))
        product.ImageUrl = req.ImageUrl.Trim();

    // Ürün değiştirildiği için yeniden yönetici onayı gerekir.
    product.IsApproved = false;

    await db.SaveChangesAsync();

    return Results.Ok(product);
}).RequireAuthorization();


// Ürünü fiziksel olarak silmek yerine pasif yap.
app.MapDelete("/products/{productId:int}", async (
    int productId,
    ClaimsPrincipal principal,
    AppDbContext db) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var product = await db.Products
        .FirstOrDefaultAsync(p => p.Id == productId);

    if (product is null)
        return Results.NotFound(new { message = "Ürün bulunamadı." });

    var ownsShop = await db.Shops.AnyAsync(s =>
        s.Id == product.ShopId &&
        s.OwnerUserId == userId.Value &&
        s.IsApproved &&
        s.IsActive);

    if (!ownsShop)
        return Results.Json(
            new { message = "Bu ürünü silme yetkiniz yok." },
            statusCode: StatusCodes.Status403Forbidden);

    product.IsActive = false;
    await db.SaveChangesAsync();

    return Results.Ok(new { message = "Ürün kaldırıldı." });
}).RequireAuthorization();



// PETSHOP PRODUCT IMAGE UPLOAD
app.MapPost("/products/{productId:int}/image", async (
    int productId,
    HttpRequest request,
    ClaimsPrincipal principal,
    AppDbContext db) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var product = await db.Products
        .FirstOrDefaultAsync(p => p.Id == productId && p.IsActive);

    if (product is null)
        return Results.NotFound(new { message = "Ürün bulunamadı." });

    var shop = await db.Shops.FirstOrDefaultAsync(s =>
        s.Id == product.ShopId &&
        s.OwnerUserId == userId.Value &&
        s.IsApproved &&
        s.IsActive);

    if (shop is null)
    {
        return Results.Json(
            new { message = "Bu ürüne fotoğraf yükleme yetkiniz yok." },
            statusCode: StatusCodes.Status403Forbidden);
    }

    if (!request.HasFormContentType)
        return Results.BadRequest(new { message = "Fotoğraf gerekli." });

    var form = await request.ReadFormAsync();
    var file = form.Files.GetFile("file");

    if (file is null || file.Length == 0)
        return Results.BadRequest(new { message = "Fotoğraf seçilmedi." });

    // 10 MB sınırı
    if (file.Length > 10 * 1024 * 1024)
        return Results.BadRequest(new { message = "Fotoğraf en fazla 10 MB olabilir." });

    var allowedTypes = new[]
    {
        "image/jpeg",
        "image/png",
        "image/webp"
    };

    if (!allowedTypes.Contains(file.ContentType.ToLowerInvariant()))
    {
        return Results.BadRequest(new
        {
            message = "Yalnızca JPG, PNG veya WEBP yüklenebilir."
        });
    }

    await using var stream = file.OpenReadStream();

    var cloudName =
        Environment.GetEnvironmentVariable("CLOUDINARY_CLOUD_NAME")?.Trim();

    var apiKey =
        Environment.GetEnvironmentVariable("CLOUDINARY_API_KEY")?.Trim();

    var apiSecret =
        Environment.GetEnvironmentVariable("CLOUDINARY_API_SECRET")?.Trim();

    if (string.IsNullOrWhiteSpace(cloudName) ||
        string.IsNullOrWhiteSpace(apiKey) ||
        string.IsNullOrWhiteSpace(apiSecret))
    {
        return Results.BadRequest(new
        {
            message = "Cloudinary ayarları eksik."
        });
    }

    var account = new Account(cloudName, apiKey, apiSecret);
    var cloudinary = new Cloudinary(account);

    var uploadParams = new ImageUploadParams
    {
        File = new FileDescription(file.FileName, stream),
        Folder = "loyalanimal/products",
        PublicId = $"product_{product.Id}_{DateTime.UtcNow.Ticks}",
        Overwrite = true
    };

    var uploadResult = await cloudinary.UploadAsync(uploadParams);

    if (uploadResult.Error != null)
    {
        return Results.BadRequest(new
        {
            message = uploadResult.Error.Message
        });
    }

    product.ImageUrl = uploadResult.SecureUrl.ToString();

    // Görsel değiştiği için ürün yeniden yönetici onayına gider.
    product.IsApproved = false;

    await db.SaveChangesAsync();

    return Results.Ok(new
    {
        message = "Ürün fotoğrafı yüklendi.",
        imageUrl = product.ImageUrl,
        product
    });
}).RequireAuthorization();



// ======================================================
// ADMIN - PRODUCT APPROVAL
// ======================================================

// Sadece admin: onay bekleyen ürünler.
app.MapGet(
    "/admin/products/pending",
    async (AppDbContext db) =>
    {
        var products = await db.Products
            .AsNoTracking()
            .Where(p => !p.IsApproved && p.IsActive)
            .OrderBy(p => p.CreatedAtUtc)
            .ToListAsync();

        return Results.Ok(products);
    })
    .RequireAuthorization("AdminOnly");

// Sadece admin: ürünü onayla.
app.MapPost(
    "/admin/products/{productId:int}/approve",
    async (int productId, AppDbContext db) =>
    {
        var product = await db.Products
            .FirstOrDefaultAsync(p => p.Id == productId);

        if (product is null)
            return Results.NotFound(new { message = "Ürün bulunamadı." });

        if (!product.IsActive)
            return Results.BadRequest(new { message = "Ürün aktif değil." });

        var shopIsApproved = await db.Shops.AnyAsync(s =>
            s.Id == product.ShopId &&
            s.IsApproved &&
            s.IsActive);

        if (!shopIsApproved)
        {
            return Results.BadRequest(new
            {
                message = "Ürünün bağlı olduğu petshop onaylı değil."
            });
        }

        product.IsApproved = true;

        await db.SaveChangesAsync();

        return Results.Ok(new
        {
            message = "Ürün onaylandı.",
            product
        });
    })
    .RequireAuthorization("AdminOnly");

// Sadece admin: ürünü reddet.
app.MapPost(
    "/admin/products/{productId:int}/reject",
    async (int productId, AppDbContext db) =>
    {
        var product = await db.Products
            .FirstOrDefaultAsync(p => p.Id == productId);

        if (product is null)
            return Results.NotFound(new { message = "Ürün bulunamadı." });

        product.IsApproved = false;
        product.IsActive = false;

        await db.SaveChangesAsync();

        return Results.Ok(new
        {
            message = "Ürün reddedildi."
        });
    })
    .RequireAuthorization("AdminOnly");


// ======================================================
// ADMIN - PETSHOP APPROVAL
// ======================================================

// Sadece admin: bekleyen petshop başvurularını getir.
app.MapGet(
    "/admin/shops/pending",
    async (AppDbContext db) =>
    {
        var shops = await db.Shops
            .AsNoTracking()
            .Where(s => !s.IsApproved && s.IsActive)
            .OrderBy(s => s.CreatedAtUtc)
            .ToListAsync();

        return Results.Ok(shops);
    })
    .RequireAuthorization("AdminOnly");

// Sadece admin: petshop başvurusunu onayla.
app.MapPost(
    "/admin/shops/{shopId:int}/approve",
    async (int shopId, AppDbContext db) =>
    {
        var shop = await db.Shops
            .FirstOrDefaultAsync(s => s.Id == shopId);

        if (shop is null)
        {
            return Results.NotFound(
                new { message = "Petshop bulunamadı." });
        }

        if (!shop.IsActive)
        {
            return Results.BadRequest(
                new { message = "Petshop aktif değil." });
        }

        if (shop.IsApproved)
        {
            return Results.Ok(new
            {
                message = "Petshop zaten onaylı.",
                shop
            });
        }

        shop.IsApproved = true;
        await db.SaveChangesAsync();

        return Results.Ok(new
        {
            message = "Petshop onaylandı.",
            shop
        });
    })
    .RequireAuthorization("AdminOnly");

// Sadece admin: petshop başvurusunu reddet.
// Şimdilik kaydı silmek yerine pasif hale getiriyoruz.
app.MapPost(
    "/admin/shops/{shopId:int}/reject",
    async (int shopId, AppDbContext db) =>
    {
        var shop = await db.Shops
            .FirstOrDefaultAsync(s => s.Id == shopId);

        if (shop is null)
        {
            return Results.NotFound(
                new { message = "Petshop bulunamadı." });
        }

        shop.IsApproved = false;
        shop.IsActive = false;

        await db.SaveChangesAsync();

        return Results.Ok(new
        {
            message = "Petshop başvurusu reddedildi."
        });
    })
    .RequireAuthorization("AdminOnly");


// ======================================================
// VETERINER KLINIKLERI
// ======================================================

// Herkes yalnızca onaylı ve aktif klinikleri görebilir.
app.MapGet("/vet-clinics", async (AppDbContext db) =>
{
    var clinics = await db.VetClinics
        .AsNoTracking()
        .Where(c => c.IsApproved && c.IsActive)
        .OrderBy(c => c.Name)
        .ToListAsync();

    return Results.Ok(clinics);
});

// Giriş yapan kullanıcı kendi başvurusunu görebilir.
app.MapGet("/vet-clinics/mine", async (
    ClaimsPrincipal principal,
    AppDbContext db) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var clinic = await db.VetClinics
        .AsNoTracking()
        .FirstOrDefaultAsync(c => c.OwnerUserId == userId.Value);

    return clinic is null
        ? Results.NotFound(new { message = "Veteriner başvurusu bulunamadı." })
        : Results.Ok(clinic);
}).RequireAuthorization();

// Giriş yapan kullanıcı klinik başvurusu oluşturabilir.
app.MapPost("/vet-clinics", async (
    CreateVetClinicRequest req,
    ClaimsPrincipal principal,
    AppDbContext db) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    if (string.IsNullOrWhiteSpace(req.Name) ||
        string.IsNullOrWhiteSpace(req.VeterinarianName) ||
        string.IsNullOrWhiteSpace(req.City) ||
        string.IsNullOrWhiteSpace(req.Address) ||
        string.IsNullOrWhiteSpace(req.Phone))
    {
        return Results.BadRequest(new
        {
            message = "Klinik adı, veteriner adı, şehir, adres ve telefon zorunludur."
        });
    }

    var alreadyExists = await db.VetClinics
        .AnyAsync(c => c.OwnerUserId == userId.Value);

    if (alreadyExists)
    {
        return Results.Conflict(new
        {
            message = "Bu hesaba ait veteriner başvurusu zaten mevcut."
        });
    }

    var clinic = new VetClinic
    {
        OwnerUserId = userId.Value,
        Name = req.Name.Trim(),
        VeterinarianName = req.VeterinarianName.Trim(),
        City = req.City.Trim(),
        Address = req.Address.Trim(),
        Phone = req.Phone.Trim(),
        Description = req.Description?.Trim() ?? "",
        IsApproved = false,
        IsActive = true,
        CreatedAtUtc = DateTime.UtcNow
    };

    db.VetClinics.Add(clinic);
    await db.SaveChangesAsync();

    return Results.Ok(new
    {
        message = "Veteriner başvurusu alındı. Yönetici onayı bekleniyor.",
        clinic
    });
}).RequireAuthorization();

// Yalnızca yönetici: bekleyen veteriner başvuruları.
app.MapGet("/admin/vet-clinics/pending", async (AppDbContext db) =>
{
    var clinics = await db.VetClinics
        .AsNoTracking()
        .Where(c => !c.IsApproved && c.IsActive)
        .OrderBy(c => c.CreatedAtUtc)
        .ToListAsync();

    return Results.Ok(clinics);
}).RequireAuthorization("AdminOnly");

// Yalnızca yönetici: başvuruyu onayla.
app.MapPost("/admin/vet-clinics/{clinicId:int}/approve", async (
    int clinicId,
    AppDbContext db) =>
{
    var clinic = await db.VetClinics
        .FirstOrDefaultAsync(c => c.Id == clinicId);

    if (clinic is null)
        return Results.NotFound(new { message = "Veteriner başvurusu bulunamadı." });

    if (!clinic.IsActive)
        return Results.BadRequest(new { message = "Başvuru aktif değil." });

    if (clinic.IsApproved)
        return Results.Ok(new { message = "Başvuru zaten onaylı.", clinic });

    clinic.IsApproved = true;
    await db.SaveChangesAsync();

    return Results.Ok(new { message = "Veteriner başvurusu onaylandı.", clinic });
}).RequireAuthorization("AdminOnly");

// Yalnızca yönetici: başvuruyu reddet.
app.MapPost("/admin/vet-clinics/{clinicId:int}/reject", async (
    int clinicId,
    AppDbContext db) =>
{
    var clinic = await db.VetClinics
        .FirstOrDefaultAsync(c => c.Id == clinicId);

    if (clinic is null)
        return Results.NotFound(new { message = "Veteriner başvurusu bulunamadı." });

    if (clinic.IsApproved)
        return Results.BadRequest(new
        {
            message = "Onaylı klinik bu başvuru reddetme işlemiyle kaldırılamaz."
        });

    clinic.IsApproved = false;
    clinic.IsActive = false;
    await db.SaveChangesAsync();

    return Results.Ok(new { message = "Veteriner başvurusu reddedildi." });
}).RequireAuthorization("AdminOnly");

// VET APPOINTMENT CREATE

app.MapPost("/vet-appointments", async (
    LoyalAnimal.Shared.CreateVetAppointmentRequest req,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var ownsPet = await db.Pets.AnyAsync(p =>
        p.Id == req.PetId &&
        p.OwnerUserId == userId.Value);

    if (!ownsPet)
        return Results.NotFound(new { message = "Evcil hayvan bulunamadı." });

    var clinic = await db.VetClinics
        .AsNoTracking()
        .FirstOrDefaultAsync(c =>
            c.Id == req.ClinicId &&
            c.IsApproved &&
            c.IsActive);

    if (clinic is null)
        return Results.NotFound(new { message = "Aktif ve onaylı klinik bulunamadı." });

    if (req.AppointmentDateUtc.Kind != DateTimeKind.Utc ||
        req.AppointmentDateUtc <= DateTime.UtcNow)
        return Results.BadRequest(new { message = "Gelecekte bir UTC randevu tarihi seçin." });

    var reason = req.Reason?.Trim() ?? "";

    if (reason.Length == 0 || reason.Length > 1000)
        return Results.BadRequest(new { message = "Randevu nedeni 1-1000 karakter olmalı." });

    var occupied = await db.VetAppointments.AnyAsync(a =>
        a.ClinicId == req.ClinicId &&
        a.AppointmentDateUtc == req.AppointmentDateUtc &&
        (a.Status == "Pending" || a.Status == "Approved"));

    if (occupied)
        return Results.Conflict(new { message = "Bu randevu saati dolu." });

    var appointment = new LoyalAnimal.Shared.VetAppointment
    {
        ClinicId = req.ClinicId,
        PetId = req.PetId,
        UserId = userId.Value,
        AppointmentDateUtc = req.AppointmentDateUtc,
        Reason = reason,
        Status = "Pending",
        CreatedAtUtc = DateTime.UtcNow
    };

    db.VetAppointments.Add(appointment);
    await db.SaveChangesAsync();

    return Results.Ok(new
    {
        message = "Randevu talebi oluşturuldu. Veteriner onayı bekleniyor.",
        appointment
    });

}).RequireAuthorization();

// VET APPOINTMENT MY LIST

app.MapGet("/vet-appointments/my", async (
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var appointments = await db.VetAppointments
        .AsNoTracking()
        .Where(a => a.UserId == userId.Value)
        .OrderByDescending(a => a.AppointmentDateUtc)
        .ToListAsync();

    return Results.Ok(appointments);

}).RequireAuthorization();

// VET CLINIC APPOINTMENT LIST

app.MapGet("/vet-clinics/{clinicId:int}/appointments", async (
    int clinicId,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var ownsClinic = await db.VetClinics.AnyAsync(c =>
        c.Id == clinicId &&
        c.OwnerUserId == userId.Value);

    if (!ownsClinic)
        return Results.NotFound(new
        {
            message = "Klinik bulunamadı veya erişim yetkiniz yok."
        });

    var appointments = await db.VetAppointments
        .AsNoTracking()
        .Where(a => a.ClinicId == clinicId)
        .OrderBy(a => a.AppointmentDateUtc)
        .ToListAsync();

    return Results.Ok(appointments);

}).RequireAuthorization();

// VET APPOINTMENT APPROVE

app.MapPost("/vet-appointments/{appointmentId:int}/approve", async (
    int appointmentId,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var appointment = await db.VetAppointments
        .FirstOrDefaultAsync(a => a.Id == appointmentId);

    if (appointment is null)
        return Results.NotFound(new { message = "Randevu bulunamadı." });

    var ownsClinic = await db.VetClinics.AnyAsync(c =>
        c.Id == appointment.ClinicId &&
        c.OwnerUserId == userId.Value &&
        c.IsApproved &&
        c.IsActive);

    if (!ownsClinic)
        return Results.NotFound(new { message = "Randevu bulunamadı veya yetkiniz yok." });

    if (appointment.Status != "Pending")
        return Results.BadRequest(new { message = "Yalnızca bekleyen randevular onaylanabilir." });

    if (appointment.AppointmentDateUtc <= DateTime.UtcNow)
        return Results.BadRequest(new { message = "Geçmiş randevular onaylanamaz." });

    appointment.Status = "Approved";

    await db.SaveChangesAsync();

    return Results.Ok(new
    {
        message = "Veteriner randevusu onaylandı.",
        appointment
    });

}).RequireAuthorization();

// VET APPOINTMENT REJECT

app.MapPost("/vet-appointments/{appointmentId:int}/reject", async (
    int appointmentId,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var appointment = await db.VetAppointments
        .FirstOrDefaultAsync(a => a.Id == appointmentId);

    if (appointment is null)
        return Results.NotFound(new { message = "Randevu bulunamadı." });

    var ownsClinic = await db.VetClinics.AnyAsync(c =>
        c.Id == appointment.ClinicId &&
        c.OwnerUserId == userId.Value &&
        c.IsApproved &&
        c.IsActive);

    if (!ownsClinic)
        return Results.NotFound(new
        {
            message = "Randevu bulunamadı veya yetkiniz yok."
        });

    if (appointment.Status != "Pending")
        return Results.BadRequest(new
        {
            message = "Yalnızca bekleyen randevular reddedilebilir."
        });

    appointment.Status = "Rejected";

    await db.SaveChangesAsync();

    return Results.Ok(new
    {
        message = "Veteriner randevusu reddedildi.",
        appointment
    });

}).RequireAuthorization();

// VET APPOINTMENT CANCEL

app.MapPost("/vet-appointments/{appointmentId:int}/cancel", async (
    int appointmentId,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var appointment = await db.VetAppointments
        .FirstOrDefaultAsync(a =>
            a.Id == appointmentId &&
            a.UserId == userId.Value);

    if (appointment is null)
        return Results.NotFound(new
        {
            message = "Randevu bulunamadı veya erişim yetkiniz yok."
        });

    if (appointment.Status != "Pending" &&
        appointment.Status != "Approved")
        return Results.BadRequest(new
        {
            message = "Bu randevu iptal edilemez."
        });

    if (appointment.AppointmentDateUtc <= DateTime.UtcNow)
        return Results.BadRequest(new
        {
            message = "Geçmiş randevular iptal edilemez."
        });

    appointment.Status = "Cancelled";

    await db.SaveChangesAsync();

    return Results.Ok(new
    {
        message = "Veteriner randevusu iptal edildi.",
        appointment
    });

}).RequireAuthorization();

// AI VETERINARIAN CHAT
app.MapPost("/ai-vet/chat", async (
    AiVetChatRequest req,
    AiVetService aiVetService,
    System.Security.Claims.ClaimsPrincipal principal,
    CancellationToken cancellationToken) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    var message = req.Message?.Trim() ?? "";

    if (string.IsNullOrWhiteSpace(message))
        return Results.BadRequest(new
        {
            message = "Lütfen bir soru yazın."
        });

    if (message.Length > 2000)
        return Results.BadRequest(new
        {
            message = "Soru en fazla 2000 karakter olabilir."
        });

    if (!aiVetService.IsConfigured)
        return Results.Problem(
            detail: "Yapay zekâ servisi henüz yapılandırılmadı.",
            statusCode: 503);

    try
    {
        var reply = await aiVetService.AskAsync(
            message,
            cancellationToken,
            req.History);

        return Results.Ok(new { reply });
    }
    catch (OperationCanceledException) when (
        cancellationToken.IsCancellationRequested)
    {
        throw;
    }
    catch (Exception)
    {
        return Results.Problem(
            detail: "Yapay zekâ yanıtı şu anda alınamıyor. Lütfen daha sonra tekrar deneyin.",
            statusCode: 502);
    }
}).RequireAuthorization();


// AI VETERINARIAN PHOTO ANALYSIS
// PET AI SPECIALIZED IMAGE ANALYSIS


// PET AI ANALYSIS HISTORY ENDPOINTS

app.MapGet("/pet-ai/history", async (
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal,
    HttpContext context,
    CancellationToken cancellationToken,
    int page = 1,
    int pageSize = 20) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    context.Response.Headers["Cache-Control"] =
        "no-store";

    if (page < 1 || page > 10000 ||
        pageSize < 1 || pageSize > 50)
    {
        return Results.BadRequest(new
        {
            message = "Gecersiz sayfalama degerleri."
        });
    }

    var query = db.PetAiAnalysisHistories
        .AsNoTracking()
        .Where(x => x.OwnerUserId == userId.Value);

    var total = await query.CountAsync(
        cancellationToken);

    var items = await query
        .OrderByDescending(x => x.AnalyzedAtUtc)
        .ThenByDescending(x => x.Id)
        .Skip((page - 1) * pageSize)
        .Take(pageSize)
        .Select(x => new
        {
            x.Id,
            type = x.AnalysisType,
            x.AnalyzedAtUtc
        })
        .ToListAsync(cancellationToken);

    return Results.Ok(new
    {
        total,
        page,
        pageSize,
        items
    });
}).RequireAuthorization();


app.MapGet("/pet-ai/history/{id:long}", async (
    long id,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal,
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    context.Response.Headers["Cache-Control"] =
        "no-store";

    if (id <= 0)
        return Results.NotFound();

    var item = await db.PetAiAnalysisHistories
        .AsNoTracking()
        .Where(x =>
            x.Id == id &&
            x.OwnerUserId == userId.Value)
        .Select(x => new
        {
            x.Id,
            type = x.AnalysisType,
            x.Reply,
            x.Disclaimer,
            x.AnalyzedAtUtc
        })
        .SingleOrDefaultAsync(cancellationToken);

    if (item is null)
        return Results.NotFound();

    return Results.Ok(item);
}).RequireAuthorization();


app.MapDelete("/pet-ai/history/{id:long}", async (
    long id,
    AppDbContext db,
    System.Security.Claims.ClaimsPrincipal principal,
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    context.Response.Headers["Cache-Control"] =
        "no-store";

    if (id <= 0)
        return Results.NotFound();

    var deleted = await db.PetAiAnalysisHistories
        .Where(x =>
            x.Id == id &&
            x.OwnerUserId == userId.Value)
        .ExecuteDeleteAsync(cancellationToken);

    if (deleted == 0)
        return Results.NotFound();

    return Results.NoContent();
}).RequireAuthorization();




// PET AI VIDEO CREATION API

app.MapPost("/pet-ai/videos", async (
    HttpContext context,
    AppDbContext db,
    PetAiVideoOptions options,
    IPetAiVideoProvider provider,
    CancellationToken cancellationToken) =>
{
    context.Response.Headers["Cache-Control"] = "no-store";

    var userId = LoyalAnimal.Server.Security
        .AuthenticatedUser.GetUserId(context.User);

    if (userId is null)
        return Results.Unauthorized();

    var exists = await db.Users.AsNoTracking()
        .AnyAsync(x => x.Id == userId.Value,
            cancellationToken);

    if (!exists)
        return Results.Unauthorized();

    if (!options.HasRequiredSettings ||
        !provider.IsConfigured)
    {
        return Results.Json(
            new
            {
                message = "AI video servisi su anda kullanilamiyor."
            },
            statusCode: 503);
    }

    // Keep creation disabled until durable storage,
    // quota and provider processing are integrated.

    return Results.Json(
        new
        {
            message = "Video olusturma henuz etkin degil."
        },
        statusCode: 503);

}).RequireAuthorization();

app.MapGet("/pet-ai/videos", async (
    HttpContext http,
    System.Security.Claims.ClaimsPrincipal principal,
    AppDbContext db,
    CancellationToken cancellationToken,
    int page = 1,
    int pageSize = 20) =>
{
    http.Response.Headers["Cache-Control"] = "no-store";

    var userId = AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    if (page < 1 || page > 10000 ||
        pageSize < 1 || pageSize > 50)
    {
        return Results.BadRequest(new
        {
            message = "Gecersiz sayfalama degerleri."
        });
    }

    var query = db.PetAiVideoJobs
        .AsNoTracking()
        .Where(x => x.OwnerUserId == userId.Value);

    var total = await query.CountAsync(
        cancellationToken);

    var items = await query
        .OrderByDescending(x => x.CreatedAtUtc)
        .ThenByDescending(x => x.Id)
        .Skip((page - 1) * pageSize)
        .Take(pageSize)
        .Select(x => new
        {
            x.Id,
            x.Status,
            x.CreatedAtUtc,
            x.StartedAtUtc,
            x.CompletedAtUtc,
            x.ExpiresAtUtc
        })
        .ToListAsync(cancellationToken);

    return Results.Ok(new
    {
        total,
        page,
        pageSize,
        items
    });
}).RequireAuthorization();


app.MapGet("/pet-ai/videos/{id:long}", async (
    long id,
    HttpContext http,
    System.Security.Claims.ClaimsPrincipal principal,
    PetAiVideoJobService service,
    CancellationToken cancellationToken) =>
{
    http.Response.Headers["Cache-Control"] = "no-store";

    var userId = AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    if (id <= 0)
        return Results.BadRequest();

    var job = await service.GetOwnedJobAsync(
        userId.Value,
        id,
        cancellationToken);

    if (job is null)
        return Results.NotFound();

    return Results.Ok(new
    {
        job.Id,
        job.Status,
        job.CreatedAtUtc,
        job.StartedAtUtc,
        job.CompletedAtUtc,
        job.ExpiresAtUtc,

        canCancel =
            job.Status == PetAiVideoJobStatus.Pending &&
            job.ProviderJobId == null &&
            job.ExpiresAtUtc > DateTime.UtcNow
    });
}).RequireAuthorization();


app.MapPost("/pet-ai/videos/{id:long}/cancel", async (
    long id,
    HttpContext http,
    System.Security.Claims.ClaimsPrincipal principal,
    PetAiVideoStateService service,
    CancellationToken cancellationToken) =>
{
    http.Response.Headers["Cache-Control"] = "no-store";

    var userId = AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    if (id <= 0)
        return Results.BadRequest();

    var result = await service.CancelPendingAsync(
        userId.Value,
        id,
        cancellationToken);

    return result switch
    {
        PetAiVideoCancelResult.Cancelled =>
            Results.NoContent(),

        PetAiVideoCancelResult.NotFound =>
            Results.NotFound(),

        _ => Results.Conflict(new
        {
            message = "Video gorevi iptal edilemez."
        })
    };
}).RequireAuthorization();


app.MapPost("/pet-ai/generate-anime", async (
    HttpContext context,
    PetAiImageService imageService,
    PetAiRequestLimiter limiter,
    AppDbContext db,
    CancellationToken cancellationToken) =>
{
    context.Response.Headers["Cache-Control"] =
        "no-store";

    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(context.User);

    if (userId is null)
        return Results.Unauthorized();

    if (!await db.Users.AnyAsync(
        x => x.Id == userId.Value,
        cancellationToken))
    {
        return Results.Unauthorized();
    }

    const long maxRequestBytes =
        PetAiImageOptions.MaxInputBytes + 65536;

    if (context.Request.ContentLength > maxRequestBytes)
    {
        return Results.StatusCode(413);
    }

    var sizeFeature = context.Features.Get<
        Microsoft.AspNetCore.Http.Features
            .IHttpMaxRequestBodySizeFeature>();

    if (sizeFeature is null || sizeFeature.IsReadOnly)
        return Results.StatusCode(503);

    sizeFeature.MaxRequestBodySize = maxRequestBytes;

    if (!context.Request.HasFormContentType ||
        !(context.Request.ContentType ?? "")
            .StartsWith(
                "multipart/form-data;",
                StringComparison.OrdinalIgnoreCase))
    {
        return Results.BadRequest(new
        {
            message = "Fotograf dosyasi gereklidir."
        });
    }

    if (!imageService.IsConfigured)
    {
        return Results.Json(new
        {
            message = "Anime servisi su anda kullanilamiyor."
        }, statusCode: 503);
    }

    byte[]? media = null;

    try
    {
        var options =
            new Microsoft.AspNetCore.Http.Features.FormOptions
            {
                MultipartBodyLengthLimit =
                    maxRequestBytes,

                ValueCountLimit = 2,
                ValueLengthLimit = 32,
                KeyLengthLimit = 64,
                MultipartHeadersCountLimit = 8,
                MultipartHeadersLengthLimit = 4096
            };

        context.Features.Set<
            Microsoft.AspNetCore.Http.Features.IFormFeature>(
                new Microsoft.AspNetCore.Http.Features.FormFeature(
                    context.Request,
                    options));

        var form = await context.Request.ReadFormAsync(
            cancellationToken);

        if (form.Files.Count != 1 ||
            form.Count != 1 ||
            form["consent"].Count != 1 ||
            form["consent"].ToString() != "true")
        {
            return Results.BadRequest(new
            {
                message = "Tek fotograf ve kullanici onayi gereklidir."
            });
        }

        var file = form.Files[0];

        if (file.Name != "file" || file.Length <= 0)
            return Results.BadRequest();

        if (file.Length > PetAiImageOptions.MaxInputBytes)
            return Results.StatusCode(413);

        using var input = file.OpenReadStream();
        using var memory = new System.IO.MemoryStream();

        var buffer = new byte[81920];

        try
        {
            while (true)
            {
                var count = await input.ReadAsync(
                    buffer.AsMemory(),
                    cancellationToken);

                if (count == 0)
                    break;

                if (memory.Length + count >
                    PetAiImageOptions.MaxInputBytes)
                {
                    return Results.StatusCode(413);
                }

                await memory.WriteAsync(
                    buffer.AsMemory(0, count),
                    cancellationToken);
            }

            media = memory.ToArray();
        }
        finally
        {
            System.Security.Cryptography
                .CryptographicOperations.ZeroMemory(buffer);

            if (memory.TryGetBuffer(out var segment))
            {
                System.Security.Cryptography
                    .CryptographicOperations.ZeroMemory(
                        segment.AsSpan());
            }
        }

        var mime = new[]
        {
            "image/jpeg",
            "image/png",
            "image/webp"
        }.FirstOrDefault(x =>
            PetAiImageService.MatchesImage(media, x));

        if (mime is null)
            return Results.StatusCode(415);

        using var lease = limiter.TryAcquire(
            userId.Value,
            out var retryAfterSeconds);

        if (lease is null)
        {
            context.Response.Headers["Retry-After"] =
                System.Math.Max(1, retryAfterSeconds)
                    .ToString(
                        System.Globalization.CultureInfo
                            .InvariantCulture);

            return Results.Json(new
            {
                message = "AI kullanim sinirina ulasildi.",
                retryAfterSeconds
            }, statusCode: 429);
        }

        PetAiImageService.GeneratedImage generated;

        try
        {
            generated =
                await imageService.GenerateAnimeAsync(
                    media,
                    mime,
                    cancellationToken);
        }
        catch (System.IO.InvalidDataException)
        {
            return Results.Json(new
            {
                message = "AI servisinden gecersiz gorsel alindi."
            }, statusCode: 502);
        }

        context.Response.Headers[
            "X-Content-Type-Options"] = "nosniff";

        return Results.File(
            generated.Bytes,
            generated.MimeType);
    }
    catch (OperationCanceledException)
        when (cancellationToken.IsCancellationRequested)
    {
        throw;
    }
    catch (OperationCanceledException)
    {
        return Results.StatusCode(504);
    }
    catch (BadHttpRequestException ex)
    {
        return Results.StatusCode(ex.StatusCode);
    }
    catch (System.IO.InvalidDataException)
    {
        return Results.BadRequest(new
        {
            message = "Fotograf veya servis yaniti gecersiz."
        });
    }
    catch
    {
        return Results.Json(new
        {
            message = "Anime fotografi olusturulamadi."
        }, statusCode: 502);
    }
    finally
    {
        if (media is not null)
        {
            System.Security.Cryptography
                .CryptographicOperations.ZeroMemory(media);
        }
    }
})
.RequireAuthorization();


app.MapPost("/pet-ai/analyze-image", async (
    AppDbContext db,
    HttpContext context,
    System.Security.Claims.ClaimsPrincipal principal,
    LoyalAnimal.Server.Services.AiVetService aiVetService,
    LoyalAnimal.Server.Services.PetAiRequestLimiter requestLimiter,
    CancellationToken cancellationToken) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    const long maxRequestBytes =
        5L * 1024 * 1024 + 65536;

    if (context.Request.ContentLength is long length &&
        length > maxRequestBytes)
        return Results.StatusCode(413);

    var sizeFeature = context.Features.Get<
        Microsoft.AspNetCore.Http.Features
            .IHttpMaxRequestBodySizeFeature>();

    if (sizeFeature is null || sizeFeature.IsReadOnly)
        return Results.StatusCode(503);

    if (sizeFeature.MaxRequestBodySize is null ||
        sizeFeature.MaxRequestBodySize > maxRequestBytes)
        sizeFeature.MaxRequestBodySize = maxRequestBytes;

    if (!context.Request.HasFormContentType ||
        context.Request.ContentType is null ||
        !context.Request.ContentType.StartsWith(
            "multipart/form-data",
            StringComparison.OrdinalIgnoreCase))
        return Results.BadRequest(new
        {
            message = "Multipart form gerekli."
        });

    context.Features.Set<
        Microsoft.AspNetCore.Http.Features.IFormFeature>(
        new Microsoft.AspNetCore.Http.Features.FormFeature(
            context.Request,
            new Microsoft.AspNetCore.Http.Features.FormOptions
            {
                MultipartBodyLengthLimit =
                    maxRequestBytes,

                ValueCountLimit = 4,

                ValueLengthLimit = 128,

                KeyLengthLimit = 64,

                MultipartHeadersCountLimit = 8,

                MultipartHeadersLengthLimit = 4096
            }));

    // PET AI REQUEST QUOTA

    using var lease = requestLimiter.TryAcquire(
        userId.Value,
        out var retryAfterSeconds);

    if (lease is null)
    {
        context.Response.Headers["Retry-After"] =
            retryAfterSeconds.ToString(
                System.Globalization.CultureInfo.InvariantCulture);

        context.Response.Headers["Cache-Control"] =
            "no-store";

        return Results.Json(
            new
            {
                message = "Analiz sinirina ulasildi. Daha sonra tekrar deneyin.",
                retryAfterSeconds
            },
            statusCode: 429);
    }

    byte[]? media = null;

    try
    {
        var form = await context.Request.ReadFormAsync(
            cancellationToken);

        if (form.Files.Count != 1 ||
            form.Count < 1 ||
            form.Count > 2 ||
            form.Keys.Any(key =>
                key != "type" &&
                key != "saveHistory") ||
            form["type"].Count != 1 ||
            (form.ContainsKey("saveHistory") &&
                form["saveHistory"].Count != 1))
            return Results.BadRequest(new
            {
                message = "Tek dosya ve analiz turu gerekli."
            });

        var type = form["type"].ToString();

        var saveHistory = false;

        if (form.ContainsKey("saveHistory") &&
            !bool.TryParse(
                form["saveHistory"].ToString(),
                out saveHistory))
        {
            return Results.BadRequest(new
            {
                message = "Gecersiz gecmis kaydetme tercihi."
            });
        }

        if (saveHistory)
        {
            var ownerExists = await db.Users
                .AnyAsync(
                    x => x.Id == userId.Value,
                    cancellationToken);

            if (!ownerExists)
                return Results.Unauthorized();
        }


        if (!LoyalAnimal.Server.Models
                .PetAiAnalysisTypes.IsImageAnalysis(type))
            return Results.BadRequest(new
            {
                message = "Gecersiz analiz turu."
            });

        var file = form.Files.GetFile("file");

        if (file is null || file.Length <= 0)
            return Results.BadRequest(new
            {
                message = "Fotograf gerekli."
            });

        if (file.Length >
            LoyalAnimal.Server.Services
                .PetAiMediaValidator.MaxImageBytes)
            return Results.StatusCode(413);

        await using var stream = file.OpenReadStream();

        media = await LoyalAnimal.Server.Services
            .PetAiMediaValidator.ReadBoundedAsync(
                stream,
                type,
                cancellationToken);

        var mime = LoyalAnimal.Server.Services
            .PetAiMediaValidator.Validate(type, media);

        if (mime is null)
            return Results.StatusCode(415);

        var prompt = LoyalAnimal.Server.Models
            .PetAiAnalysisTypes.GetPrompt(type);

        using var analysisTimeout =
            CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken);

        analysisTimeout.CancelAfter(
            TimeSpan.FromSeconds(60));

        var reply = await aiVetService.AnalyzeImageAsync(
            prompt,
            media,
            mime,
            analysisTimeout.Token);

        if (string.IsNullOrWhiteSpace(reply) ||
            reply.Length > 16000)
            return Results.Problem(
                detail: "Analiz yaniti alinamadi.",
                statusCode: 502);

        var analyzedAtUtc = DateTime.UtcNow;

        var disclaimer = type == "Breed"
            ? "Irk tahmini kesin genetik sonuc degildir."
            : "Bu analiz veteriner muayenesi ve teshisi yerine gecmez.";

        long? historyId = null;

        if (saveHistory)
        {
            await using var transaction =
                await db.Database.BeginTransactionAsync(
                    System.Data.IsolationLevel.Serializable,
                    cancellationToken);

            var historyCount =
                await db.PetAiAnalysisHistories
                    .CountAsync(
                        x => x.OwnerUserId == userId.Value,
                        cancellationToken);

            if (historyCount >= 1000)
            {
                return Results.Conflict(new
                {
                    message = "Analiz gecmisi kayit siniri doldu."
                });
            }

            var history =
                new LoyalAnimal.Server.Models.PetAiAnalysisHistory
                {
                    OwnerUserId = userId.Value,
                    AnalysisType = type,
                    Reply = reply,
                    Disclaimer = disclaimer,
                    AnalyzedAtUtc = analyzedAtUtc
                };

            db.PetAiAnalysisHistories.Add(history);

            await db.SaveChangesAsync(
                cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);

            historyId = history.Id;
        }

        context.Response.Headers["Cache-Control"] =
            "no-store";

        return Results.Ok(new
        {
            type,
            reply,
            analyzedAtUtc,
            disclaimer,
            historyId
        });
    }
    catch (OperationCanceledException) when (
        cancellationToken.IsCancellationRequested)
    {
        throw;
    }
    catch (OperationCanceledException)
    {
        return Results.Problem(
            detail: "Analiz zaman asimina ugradi.",
            statusCode: 504);
    }
    catch (BadHttpRequestException ex)
    {
        return Results.StatusCode(ex.StatusCode);
    }
    catch (InvalidDataException)
    {
        return Results.BadRequest(new
        {
            message = "Gecersiz veya buyuk medya dosyasi."
        });
    }
    catch (Exception)
    {
        return Results.Problem(
            detail: "Analiz su anda yapilamiyor.",
            statusCode: 502);
    }
    finally
    {
        if (media is not null)
            System.Security.Cryptography
                .CryptographicOperations.ZeroMemory(media);
    }
}).RequireAuthorization();


app.MapPost("/pet-ai/analyze-audio", async (
    AppDbContext db,
    HttpContext context,
    System.Security.Claims.ClaimsPrincipal principal,
    LoyalAnimal.Server.Services.AiVetService aiVetService,
    LoyalAnimal.Server.Services.PetAiRequestLimiter requestLimiter,
    CancellationToken cancellationToken) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser
            .GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    const long maxRequestBytes =
        10L * 1024 * 1024 + 65536;

    if (context.Request.ContentLength is long length &&
        length > maxRequestBytes)
        return Results.StatusCode(413);

    var sizeFeature = context.Features.Get<
        Microsoft.AspNetCore.Http.Features
            .IHttpMaxRequestBodySizeFeature>();

    if (sizeFeature is null || sizeFeature.IsReadOnly)
        return Results.StatusCode(503);

    if (sizeFeature.MaxRequestBodySize is null ||
        sizeFeature.MaxRequestBodySize > maxRequestBytes)
        sizeFeature.MaxRequestBodySize = maxRequestBytes;

    if (!context.Request.HasFormContentType ||
        context.Request.ContentType is null ||
        !context.Request.ContentType.StartsWith(
            "multipart/form-data",
            StringComparison.OrdinalIgnoreCase))
        return Results.BadRequest(new
        {
            message = "Multipart form gerekli."
        });

    context.Features.Set<
        Microsoft.AspNetCore.Http.Features.IFormFeature>(
        new Microsoft.AspNetCore.Http.Features.FormFeature(
            context.Request,
            new Microsoft.AspNetCore.Http.Features.FormOptions
            {
                MultipartBodyLengthLimit =
                    maxRequestBytes,

                ValueCountLimit = 4,

                ValueLengthLimit = 128,

                KeyLengthLimit = 64,

                MultipartHeadersCountLimit = 8,

                MultipartHeadersLengthLimit = 4096
            }));

    // PET AI AUDIO REQUEST QUOTA

    using var lease = requestLimiter.TryAcquire(
        userId.Value,
        out var retryAfterSeconds);

    if (lease is null)
    {
        context.Response.Headers["Retry-After"] =
            retryAfterSeconds.ToString(
                System.Globalization.CultureInfo.InvariantCulture);

        context.Response.Headers["Cache-Control"] =
            "no-store";

        return Results.Json(
            new
            {
                message = "Analiz sinirina ulasildi. Daha sonra tekrar deneyin.",
                retryAfterSeconds
            },
            statusCode: 429);
    }

    byte[]? media = null;

    try
    {
        var form = await context.Request.ReadFormAsync(
            cancellationToken);

        if (form.Files.Count != 1 ||
            form.Count < 1 ||
            form.Count > 2 ||
            form.Keys.Any(key =>
                key != "type" &&
                key != "saveHistory") ||
            form["type"].Count != 1 ||
            (form.ContainsKey("saveHistory") &&
                form["saveHistory"].Count != 1))
            return Results.BadRequest(new
            {
                message = "Tek dosya ve analiz turu gerekli."
            });

        var type = form["type"].ToString();

        var saveHistory = false;

        if (form.ContainsKey("saveHistory") &&
            !bool.TryParse(
                form["saveHistory"].ToString(),
                out saveHistory))
        {
            return Results.BadRequest(new
            {
                message = "Gecersiz gecmis kaydetme tercihi."
            });
        }

        if (saveHistory)
        {
            var ownerExists = await db.Users
                .AnyAsync(
                    x => x.Id == userId.Value,
                    cancellationToken);

            if (!ownerExists)
                return Results.Unauthorized();
        }


        if (!LoyalAnimal.Server.Models
                .PetAiAnalysisTypes.IsAudioAnalysis(type))
            return Results.BadRequest(new
            {
                message = "Gecersiz analiz turu."
            });

        var file = form.Files.GetFile("file");

        if (file is null || file.Length <= 0)
            return Results.BadRequest(new
            {
                message = "Ses dosyasi gerekli."
            });

        if (file.Length >
            LoyalAnimal.Server.Services
                .PetAiMediaValidator.MaxAudioBytes)
            return Results.StatusCode(413);

        await using var stream = file.OpenReadStream();

        media = await LoyalAnimal.Server.Services
            .PetAiMediaValidator.ReadBoundedAsync(
                stream,
                type,
                cancellationToken);

        var mime = LoyalAnimal.Server.Services
            .PetAiMediaValidator.Validate(type, media);

        if (mime is null)
            return Results.StatusCode(415);

        var prompt = LoyalAnimal.Server.Models
            .PetAiAnalysisTypes.GetPrompt(type);

        using var analysisTimeout =
            CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken);

        analysisTimeout.CancelAfter(
            TimeSpan.FromSeconds(60));

        var reply = await aiVetService.AnalyzeAudioAsync(
            prompt,
            media,
            mime,
            analysisTimeout.Token);

        if (string.IsNullOrWhiteSpace(reply) ||
            reply.Length > 16000)
            return Results.Problem(
                detail: "Analiz yaniti alinamadi.",
                statusCode: 502);

        var analyzedAtUtc = DateTime.UtcNow;

        var disclaimer = "Ses analizi kesin bir tercume veya veteriner teshisi degildir.";

        long? historyId = null;

        if (saveHistory)
        {
            await using var transaction =
                await db.Database.BeginTransactionAsync(
                    System.Data.IsolationLevel.Serializable,
                    cancellationToken);

            var historyCount =
                await db.PetAiAnalysisHistories
                    .CountAsync(
                        x => x.OwnerUserId == userId.Value,
                        cancellationToken);

            if (historyCount >= 1000)
            {
                return Results.Conflict(new
                {
                    message = "Analiz gecmisi kayit siniri doldu."
                });
            }

            var history =
                new LoyalAnimal.Server.Models.PetAiAnalysisHistory
                {
                    OwnerUserId = userId.Value,
                    AnalysisType = type,
                    Reply = reply,
                    Disclaimer = disclaimer,
                    AnalyzedAtUtc = analyzedAtUtc
                };

            db.PetAiAnalysisHistories.Add(history);

            await db.SaveChangesAsync(
                cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);

            historyId = history.Id;
        }

        context.Response.Headers["Cache-Control"] =
            "no-store";

        return Results.Ok(new
        {
            type,
            reply,
            analyzedAtUtc,
            disclaimer,
            historyId
        });
    }
    catch (OperationCanceledException) when (
        cancellationToken.IsCancellationRequested)
    {
        throw;
    }
    catch (OperationCanceledException)
    {
        return Results.Problem(
            detail: "Analiz zaman asimina ugradi.",
            statusCode: 504);
    }
    catch (BadHttpRequestException ex)
    {
        return Results.StatusCode(ex.StatusCode);
    }
    catch (InvalidDataException)
    {
        return Results.BadRequest(new
        {
            message = "Gecersiz veya buyuk medya dosyasi."
        });
    }
    catch (Exception)
    {
        return Results.Problem(
            detail: "Analiz su anda yapilamiyor.",
            statusCode: 502);
    }
    finally
    {
        if (media is not null)
            System.Security.Cryptography
                .CryptographicOperations.ZeroMemory(media);
    }
}).RequireAuthorization();

app.MapPost("/ai-vet/analyze-image", async (
    HttpRequest request,
    AiVetService aiVetService,
    System.Security.Claims.ClaimsPrincipal principal,
    CancellationToken cancellationToken) =>
{
    var userId =
        LoyalAnimal.Server.Security.AuthenticatedUser.GetUserId(principal);

    if (userId is null)
        return Results.Unauthorized();

    if (!request.HasFormContentType)
        return Results.BadRequest(new { message = "Fotoğraf gerekli." });

    var form = await request.ReadFormAsync(cancellationToken);
    var file = form.Files.GetFile("file");
    var prompt = form["prompt"].ToString().Trim();

    if (file is null || file.Length == 0)
        return Results.BadRequest(new { message = "Fotoğraf seçilmedi." });

    if (file.Length > 10 * 1024 * 1024)
        return Results.BadRequest(new { message = "Fotoğraf en fazla 10 MB olabilir." });

    var mimeType = file.ContentType.ToLowerInvariant();

    if (mimeType is not ("image/jpeg" or "image/png" or "image/webp"))
        return Results.BadRequest(new
        {
            message = "Yalnızca JPG, PNG veya WEBP desteklenir."
        });

    if (prompt.Length > 2000)
        return Results.BadRequest(new { message = "Açıklama en fazla 2000 karakter olabilir." });

    if (string.IsNullOrWhiteSpace(prompt))
        prompt = "Bu evcil hayvan fotoğrafını genel gözlem açısından değerlendir. Görülebilen özellikleri, sınırlılıkları ve dikkat edilmesi gereken belirtileri açıkla.";

    if (!aiVetService.IsConfigured)
        return Results.Problem(
            detail: "Yapay zekâ servisi henüz yapılandırılmadı.",
            statusCode: 503);

    try
    {
        await using var stream = file.OpenReadStream();
        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory, cancellationToken);

        var reply = await aiVetService.AnalyzeImageAsync(
            prompt,
            memory.ToArray(),
            mimeType,
            cancellationToken);

        return Results.Ok(new { reply });
    }
    catch (OperationCanceledException) when (
        cancellationToken.IsCancellationRequested)
    {
        throw;
    }
    catch (Exception)
    {
        return Results.Problem(
            detail: "Fotoğraf analizi şu anda yapılamıyor. Lütfen tekrar deneyin.",
            statusCode: 502);
    }
}).RequireAuthorization();


// PAYTR RESULT ENDPOINTS
LoyalAnimal.Server.Services.Payments.PayTrResultEndpoints
    .MapPayTrResultEndpoints(app);


LoyalAnimal.Server.Services.Payments.PayTrRecoveryEndpoints
    .MapPayTrRecoveryEndpoints(app);

LoyalAnimal.Server.Services.Payments.Refunds.PayTrRefundReadEndpoints.MapPayTrRefundReadEndpoints(app);
LoyalAnimal.Server.Services.Payments.Refunds.PayTrRefundWriteEndpoints.Map(app);

if (app.Services.GetRequiredService<LoyalAnimal.Server.Services.Payments.PayTrOptions>().RefundSandbox)
    LoyalAnimal.Server.Services.Payments.Refunds.PayTrSandbox.Map(app.MapGroup("/test"));
LoyalAnimal.Server.Services.Payments.Subscriptions.StoreSubscriptionEndpoints.Map(app);

LoyalAnimal.Server.Services.Payments.Subscriptions.StorePurchaseWriteEndpoints.Map(app);

app.Run();


// PostgreSQL URL converter
static string ConvertDatabaseUrl(string databaseUrl)
{
    var uri = new Uri(databaseUrl);
    var userInfo = uri.UserInfo.Split(':', 2);

    var username = Uri.UnescapeDataString(userInfo[0]);
    var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "";
    var port = uri.Port > 0 ? uri.Port : 5432;

    return
        $"Host={uri.Host};" +
        $"Port={port};" +
        $"Database={uri.AbsolutePath.TrimStart('/')};" +
        $"Username={username};" +
        $"Password={password};" +
        $"SSL Mode=Require;" +
        $"Trust Server Certificate=true;";
}


// DTO
static AppUserDto ToDto(User u) => new()
{
    Id = u.Id,
    DisplayName = u.Username,
    City = u.City,
    Age = u.Age,
    Gender = u.Gender,
    PhotoUrl = u.PhotoUrl ?? "",
    CreatedAt = u.CreatedAtUtc
};


public class UpdateProfileRequest
{
    public string DisplayName { get; set; } = "";
    public string City { get; set; } = "";
    public int Age { get; set; }
    public string Gender { get; set; } = "";
}

public class CreateUserRequest
{
    public string DisplayName { get; set; } = "";
    public string City { get; set; } = "";
    public int Age { get; set; }
    public string Gender { get; set; } = "";
    public string PhotoUrl { get; set; } = "";
}

public class SwipeRequest
{
    public int FromUserId { get; set; }
    public int ToUserId { get; set; }
    public bool IsLike { get; set; }
}

public class SwipeResponse
{
    public bool Matched { get; set; }
}

public class SendMessageRequest
{
    public int SenderUserId { get; set; }
    public int ReceiverUserId { get; set; }
    public string Text { get; set; } = "";
}

public class AppUserDto
{
    public int Id { get; set; }
    public string DisplayName { get; set; } = "";
    public string City { get; set; } = "";
    public int Age { get; set; }
    public string Gender { get; set; } = "";
    public string PhotoUrl { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public class MessageDto
{
    public int Id { get; set; }
    public int SenderUserId { get; set; }
    public int ReceiverUserId { get; set; }
    public string Text { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}


public class UserBlockRequest
{
    public int BlockerUserId { get; set; }
    public int BlockedUserId { get; set; }
}

public class UserReportRequest
{
    public int ReporterUserId { get; set; }
    public int ReportedUserId { get; set; }
    public string Reason { get; set; } = "";
    public string Details { get; set; } = "";
}

public class UpdatePhotoRequest
{
    public string PhotoUrl { get; set; } = "";
}





public class CreateShopRequest
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string City { get; set; } = "";
    public string LogoUrl { get; set; } = "";
}

public class CreateProductRequest
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Category { get; set; } = "";
    public decimal Price { get; set; }
    public int Stock { get; set; }
    public string ImageUrl { get; set; } = "";
}

public class UpdateProductRequest
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Category { get; set; } = "";
    public decimal Price { get; set; }
    public int Stock { get; set; }
    public string ImageUrl { get; set; } = "";
}


public class CreateOrderRequest
{
    public string ShippingFullName { get; set; } = string.Empty;

    public string ShippingPhone { get; set; } = string.Empty;

    public string ShippingAddress { get; set; } = string.Empty;

    public string ShippingCity { get; set; } = string.Empty;

    public string ShippingDistrict { get; set; } = string.Empty;
}
