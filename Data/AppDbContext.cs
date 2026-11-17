using Microsoft.EntityFrameworkCore;
using LoyalAnimal.Shared;

namespace LoyalAnimal.Server.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    // MEVCUT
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
}