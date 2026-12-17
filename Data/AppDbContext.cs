using LoyalAnimal.Server.Models;
using Microsoft.EntityFrameworkCore;
using LoyalAnimal.Shared;

namespace LoyalAnimal.Server.Data;

public class AppDbContext : DbContext
{
    public Microsoft.EntityFrameworkCore.DbSet<
        LoyalAnimal.Server.Models.PaymentRefund>
        PaymentRefunds =>
        Set<LoyalAnimal.Server.Models.PaymentRefund>();



    public DbSet<LoyalAnimal.Server.Models.PaymentTransaction> PaymentTransactions
        => Set<LoyalAnimal.Server.Models.PaymentTransaction>();



    // PET SITTER AND WALK TRACKING
    public DbSet<PetSitter> PetSitters { get; set; } = null!;
    public DbSet<PetSitterService> PetSitterServices { get; set; } = null!;
    public DbSet<PetSitterAvailability> PetSitterAvailabilities { get; set; } = null!;
    public DbSet<PetSitterBooking> PetSitterBookings { get; set; } = null!;
    public DbSet<PetSitterReview> PetSitterReviews { get; set; } = null!;
    public DbSet<PetWalkSession> PetWalkSessions { get; set; } = null!;
    public DbSet<PetWalkLocation> PetWalkLocations { get; set; } = null!;
    public DbSet<PetWalkPhoto> PetWalkPhotos { get; set; } = null!;
    public DbSet<PetWalkEvent> PetWalkEvents { get; set; } = null!;
    public DbSet<LoyalAnimal.Shared.PetWeightMeasurement> PetWeightMeasurements => Set<LoyalAnimal.Shared.PetWeightMeasurement>();

    public DbSet<LoyalAnimal.Server.Models.PetAiAnalysisHistory> PetAiAnalysisHistories
        => Set<LoyalAnimal.Server.Models.PetAiAnalysisHistory>();


    public DbSet<PetCareReminder> PetCareReminders { get; set; } = null!;

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    // MEVCUT
    public DbSet<TestSellerBalance> TestSellerBalances => Set<TestSellerBalance>();
    public DbSet<TestSellerDraft> TestSellerDrafts => Set<TestSellerDraft>();
    public DbSet<PayTrSellerTransferRecord> PayTrSellerTransfers => Set<PayTrSellerTransferRecord>();
    public DbSet<RefundAudit> RefundDecisions => Set<RefundAudit>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Pet> Pets => Set<Pet>();

    // KAYIP HAYVAN ILANLARI
    public DbSet<LostPetListing> LostPetListings => Set<LostPetListing>();

    public DbSet<PetContactRequest> PetContactRequests => Set<PetContactRequest>();

    // PETSHOP
    public DbSet<Shop> Shops => Set<Shop>();
    public DbSet<Product> Products => Set<Product>();

    // SEPET VE SIPARISLER
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<ShopOrderFulfillment> ShopOrderFulfillments => Set<ShopOrderFulfillment>();
    public DbSet<PetVaccination> PetVaccinations => Set<PetVaccination>();

    public DbSet<VetClinic> VetClinics => Set<VetClinic>();
    public DbSet<VetAppointment> VetAppointments => Set<VetAppointment>();

    // 🔥 EKLEMEN GEREKENLER
    public DbSet<Swipe> Swipes => Set<Swipe>();
    public DbSet<Match> Matches => Set<Match>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<UserBlock> UserBlocks => Set<UserBlock>();
    public DbSet<UserReport> UserReports => Set<UserReport>();

    public DbSet<LoyalAnimal.Server.Models.CloudinaryDeletionJob> CloudinaryDeletionJobs => Set<LoyalAnimal.Server.Models.CloudinaryDeletionJob>();

    // PET SITTER MODULE CONFIGURATION
    public DbSet<PetAiVideoJob> PetAiVideoJobs => Set<PetAiVideoJob>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {

        modelBuilder.ApplyConfiguration(
            new LoyalAnimal.Server.Data.Configurations
                .StoreSubscriptionConfiguration());

        modelBuilder.ApplyConfiguration(new LoyalAnimal.Server.Data.Configurations.PayTrSellerTransferConfiguration());
        modelBuilder.Entity<TestSellerBalance>().HasKey(x => new { x.RefundId, x.ShopId });
        modelBuilder.Entity<TestSellerDraft>().HasIndex(x => new { x.PaymentId, x.ShopId }).IsUnique();
        // PAYTR REFUND ENTITY MAPPING
        modelBuilder.Entity<LoyalAnimal.Server.Models.PaymentRefund>(entity =>
        {
            entity.ToTable("PaymentRefunds");

            entity.HasKey(x => x.Id);

            entity.HasIndex(x => x.ReferenceNo)
                .IsUnique();

            entity.HasIndex(x => new
            {
                x.PaymentId,
                x.Status
            });

            entity.HasIndex(x => new
            {
                x.RequestedByUserId,
                x.CreatedAtUtc
            });

            entity.Property(x => x.ReferenceNo)
                .HasMaxLength(64)
                .IsRequired();

            entity.Property(x => x.Currency)
                .HasMaxLength(3)
                .IsRequired();

            entity.Property(x => x.Status)
                .HasMaxLength(32)
                .IsRequired();

            entity.Property(x => x.Reason)
                .HasMaxLength(500)
                .IsRequired();

            entity.HasOne<
                LoyalAnimal.Server.Models.PaymentTransaction>()
                .WithMany()
                .HasForeignKey(x => x.PaymentId)
                .OnDelete(DeleteBehavior.Restrict);
        });


        // PAYTR PAYMENT TRANSACTION MAPPING
        modelBuilder.Entity<LoyalAnimal.Server.Models.PaymentTransaction>(entity =>
        {
            entity.ToTable("PaymentTransactions");

            entity.HasKey(x => x.Id);

            entity.Property(x => x.MerchantOid)
                .IsRequired()
                .HasMaxLength(64);

            entity.Property(x => x.Provider)
                .IsRequired()
                .HasMaxLength(32);

            entity.Property(x => x.Purpose)
                .IsRequired()
                .HasMaxLength(32);

            entity.Property(x => x.Currency)
                .IsRequired()
                .HasMaxLength(3);

            entity.Property(x => x.Status)
                .IsRequired()
                .HasMaxLength(32);

            entity.HasIndex(x => x.MerchantOid)
                .IsUnique();
            // PAYTR ACTIVE PAYMENT UNIQUE INDEX

            entity.HasIndex(x => new
            {
                x.Purpose,
                x.ReferenceId,
                x.IsTestMode
            }, "IX_PaymentTransactions_ActiveReference")
                .IsUnique()
                .HasFilter(
                    "\"Status\" <> 'Failed'");


            entity.HasIndex(x => new
            {
                x.BuyerUserId,
                x.CreatedAtUtc
            });

            entity.HasIndex(x => new
            {
                x.Purpose,
                x.ReferenceId,
                x.IsTestMode
            });

            entity.HasIndex(x => new
            {
                x.Status,
                x.CreatedAtUtc
            });
        });




        modelBuilder.Entity<PetAiVideoJob>(entity =>
        {
            entity.Property(x => x.IdempotencyKey)
                .HasMaxLength(64);

            entity.Property(x => x.InputSha256)
                .HasMaxLength(64);

            entity.Property(x => x.InputStorageKey)
                .HasMaxLength(512);

            entity.Property(x => x.InputMimeType)
                .HasMaxLength(64);

            entity.HasIndex(x => x.InputStorageKey);


            entity.HasIndex(x => new
            {
                x.OwnerUserId,
                x.IdempotencyKey
            }).IsUnique();
        });

        modelBuilder.Entity<PetAiVideoJob>(entity =>
        {
            entity.ToTable("PetAiVideoJobs");

            entity.HasKey(x => x.Id);

            entity.Property(x => x.Status)
                .IsRequired()
                .HasMaxLength(32);

            entity.Property(x => x.ProviderJobId)
                .HasMaxLength(256);

            entity.Property(x => x.VideoStorageKey)
                .HasMaxLength(512);

            entity.Property(x => x.ErrorCode)
                .HasMaxLength(64);

            entity.Property(x => x.CreatedAtUtc)
                .HasConversion(
                    v => v,
                    v => DateTime.SpecifyKind(
                        v, DateTimeKind.Utc));

            entity.HasIndex(x => new
            {
                x.OwnerUserId,
                x.CreatedAtUtc,
                x.Id
            });

            entity.HasIndex(x => new
            {
                x.Status,
                x.LastCheckedAtUtc
            });

            entity.HasIndex(x => x.ExpiresAtUtc);

            entity.HasIndex(x => x.ProviderJobId);


            entity.Property(x => x.StartedAtUtc)
                .HasConversion(
                    v => v,
                    v => v.HasValue
                        ? DateTime.SpecifyKind(
                            v.Value, DateTimeKind.Utc)
                        : (DateTime?)null);


            entity.Property(x => x.CompletedAtUtc)
                .HasConversion(
                    v => v,
                    v => v.HasValue
                        ? DateTime.SpecifyKind(
                            v.Value, DateTimeKind.Utc)
                        : (DateTime?)null);


            entity.Property(x => x.ExpiresAtUtc)
                .HasConversion(
                    v => v,
                    v => v.HasValue
                        ? DateTime.SpecifyKind(
                            v.Value, DateTimeKind.Utc)
                        : (DateTime?)null);


            entity.Property(x => x.LastCheckedAtUtc)
                .HasConversion(
                    v => v,
                    v => v.HasValue
                        ? DateTime.SpecifyKind(
                            v.Value, DateTimeKind.Utc)
                        : (DateTime?)null);

            entity.HasOne<LoyalAnimal.Shared.User>()
                .WithMany()
                .HasForeignKey(x => x.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });



        // PET AI ANALYSIS HISTORY
        modelBuilder.Entity<LoyalAnimal.Server.Models.PetAiAnalysisHistory>(entity =>
        {
            entity.ToTable("PetAiAnalysisHistories");

            entity.HasKey(x => x.Id);

            entity.Property(x => x.AnalysisType)
                .IsRequired()
                .HasMaxLength(32);

            entity.Property(x => x.Reply)
                .IsRequired()
                .HasMaxLength(16000);

            entity.Property(x => x.Disclaimer)
                .IsRequired()
                .HasMaxLength(2000);

            entity.Property(x => x.AnalyzedAtUtc)
                .HasConversion(
                    value => value,
                    value => System.DateTime.SpecifyKind(
                        value,
                        System.DateTimeKind.Utc));

            entity.HasIndex(x => new
            {
                x.OwnerUserId,
                x.AnalyzedAtUtc,
                x.Id
            });

            entity.HasOne<LoyalAnimal.Shared.User>()
                .WithMany()
                .HasForeignKey(x => x.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<LoyalAnimal.Shared.PetWeightMeasurement>(entity =>
        {
            // PET WEIGHT UTC CONVERSIONS
            entity.Property(x => x.MeasuredAtUtc)
                .HasConversion(
                    value => value,
                    value => System.DateTime.SpecifyKind(
                        value,
                        System.DateTimeKind.Utc));

            entity.Property(x => x.CreatedAtUtc)
                .HasConversion(
                    value => value,
                    value => System.DateTime.SpecifyKind(
                        value,
                        System.DateTimeKind.Utc));

            entity.ToTable("PetWeightMeasurements", table =>
            {
                table.HasCheckConstraint(
                    "CK_PetWeightMeasurements_WeightGrams",
                    "\"WeightGrams\" >= 1 AND \"WeightGrams\" <= 2000000");
            });

            entity.HasKey(x => x.Id);

            entity.Property(x => x.Notes)
                .HasMaxLength(1000)
                .IsRequired();

            entity.HasIndex(x => new
            {
                x.PetId,
                x.MeasuredAtUtc
            });

            entity.HasIndex(x => new
            {
                x.OwnerUserId,
                x.PetId
            });

            entity.HasOne<Pet>()
                .WithMany()
                .HasForeignKey(x => x.PetId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });


        modelBuilder.Entity<PetSitter>(e =>
        {
            e.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(x => x.OwnerUserId).IsUnique();
            e.HasIndex(x => new { x.City, x.District });
            e.HasIndex(x => new { x.IsApproved, x.IsActive });

            e.Property(x => x.DisplayName).HasMaxLength(150);
            e.Property(x => x.Description).HasMaxLength(3000);
            e.Property(x => x.City).HasMaxLength(100);
            e.Property(x => x.District).HasMaxLength(100);
        });

        modelBuilder.Entity<PetSitterService>(e =>
        {
            e.HasOne<PetSitter>()
                .WithMany()
                .HasForeignKey(x => x.PetSitterId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(x => new { x.PetSitterId, x.IsActive });
            e.Property(x => x.Price).HasPrecision(12, 2);
            e.Property(x => x.Currency).HasMaxLength(3);
            e.Property(x => x.ServiceType).HasMaxLength(50);
            e.Property(x => x.Description).HasMaxLength(2000);
        });

        modelBuilder.Entity<PetSitterAvailability>(e =>
        {
            e.HasOne<PetSitter>()
                .WithMany()
                .HasForeignKey(x => x.PetSitterId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(x => new
            {
                x.PetSitterId,
                x.StartAtUtc,
                x.EndAtUtc
            }).IsUnique();
        });

        modelBuilder.Entity<PetSitterBooking>(e =>
        {
            e.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne<Pet>()
                .WithMany()
                .HasForeignKey(x => x.PetId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne<PetSitter>()
                .WithMany()
                .HasForeignKey(x => x.PetSitterId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne<PetSitterService>()
                .WithMany()
                .HasForeignKey(x => x.ServiceId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(x => new
            {
                x.PetSitterId,
                x.StartAtUtc,
                x.EndAtUtc
            });

            e.HasIndex(x => new { x.UserId, x.Status });
            e.HasIndex(x => x.PetId);

            e.Property(x => x.TotalPrice).HasPrecision(12, 2);
            e.Property(x => x.Currency).HasMaxLength(3);
            e.Property(x => x.Status).HasMaxLength(30);
            e.Property(x => x.PaymentStatus).HasMaxLength(30);
            e.Property(x => x.Notes).HasMaxLength(2000);
        });

        modelBuilder.Entity<PetSitterReview>(e =>
        {
            e.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne<PetSitter>()
                .WithMany()
                .HasForeignKey(x => x.PetSitterId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne<PetSitterBooking>()
                .WithMany()
                .HasForeignKey(x => x.BookingId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(x => x.BookingId).IsUnique();
            e.HasIndex(x => x.PetSitterId);
            e.Property(x => x.Comment).HasMaxLength(2000);
        });

        modelBuilder.Entity<PetWalkSession>(e =>
        {
            e.HasOne<Pet>()
                .WithMany()
                .HasForeignKey(x => x.PetId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne<PetSitterBooking>()
                .WithMany()
                .HasForeignKey(x => x.BookingId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne<PetSitter>()
                .WithMany()
                .HasForeignKey(x => x.PetSitterId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(x => x.BookingId).IsUnique();
            e.HasIndex(x => x.PetSitterId);
            e.Property(x => x.Status).HasMaxLength(30);
        });

        modelBuilder.Entity<PetWalkLocation>(e =>
        {
            e.HasOne<PetWalkSession>()
                .WithMany()
                .HasForeignKey(x => x.WalkSessionId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasIndex(x => new
            {
                x.WalkSessionId,
                x.RecordedAtUtc
            });
        });

        modelBuilder.Entity<PetWalkPhoto>(e =>
        {
            e.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.UploadedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne<PetWalkSession>()
                .WithMany()
                .HasForeignKey(x => x.WalkSessionId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasIndex(x => x.WalkSessionId);
            e.Property(x => x.Description).HasMaxLength(1000);
        });

        modelBuilder.Entity<PetWalkEvent>(e =>
        {
            e.HasOne<PetWalkSession>()
                .WithMany()
                .HasForeignKey(x => x.WalkSessionId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasIndex(x => new
            {
                x.WalkSessionId,
                x.CreatedAtUtc
            });

            e.Property(x => x.EventType).HasMaxLength(50);
            e.Property(x => x.Notes).HasMaxLength(2000);
        });

        modelBuilder.Entity<PetCareReminder>(e =>
        {
            e.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne<Pet>()
                .WithMany()
                .HasForeignKey(x => x.PetId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne<PetSitterBooking>()
                .WithMany()
                .HasForeignKey(x => x.BookingId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(x => new
            {
                x.OwnerUserId,
                x.IsCompleted,
                x.ScheduledAtUtc
            });

            e.HasIndex(x => x.PetId);
            e.Property(x => x.Title).HasMaxLength(150);
            e.Property(x => x.Description).HasMaxLength(2000);
            e.Property(x => x.CareType).HasMaxLength(50);
        });
    }

}