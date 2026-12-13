using Microsoft.EntityFrameworkCore;
using StockPilot.Api.Models;

namespace StockPilot.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }
    public DbSet<Product> Products => Set<Product>();

    public DbSet<Category> Categories => Set<Category>();

    public DbSet<User> Users => Set<User>();

    public DbSet<Supplier> Suppliers => Set<Supplier>();

    public DbSet<ProductFamily> ProductFamilies => Set<ProductFamily>();

    public DbSet<Store> Stores => Set<Store>();

    public DbSet<ProductStock> ProductStocks => Set<ProductStock>();

    public DbSet<ImportBatch> ImportBatches => Set<ImportBatch>();
    public DbSet<LowStockAlert> LowStockAlerts => Set<LowStockAlert>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>()
            .HasOne(p => p.Category)
            .WithMany(c => c.Products)
            .HasForeignKey(p => p.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Product>()
            .HasOne(p => p.Supplier)
            .WithMany(s => s.Products)
            .HasForeignKey(p => p.SupplierId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Product>()
            .HasOne(p => p.ProductFamily)
            .WithMany(f => f.Products)
            .HasForeignKey(p => p.ProductFamilyId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<User>()
            .HasIndex(u => u.Email)
            .IsUnique();

        modelBuilder.Entity<User>()
            .HasOne(u => u.Store)
            .WithMany()
            .HasForeignKey(u => u.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Store>()
            .HasIndex(s => s.IsCentral)
            .IsUnique()
            .HasFilter("\"IsCentral\" = true");

        modelBuilder.Entity<Store>()
            .HasIndex(s => s.Code)
            .IsUnique();

        modelBuilder.Entity<User>()
            .ToTable(t => t.HasCheckConstraint(
                "CK_Users_StoreId_Required_Unless_Admin",
                "\"Role\" = 'Admin' OR \"StoreId\" IS NOT NULL"));

        modelBuilder.Entity<ProductStock>()
            .HasOne(ps => ps.Product)
            .WithMany(p => p.ProductStocks)
            .HasForeignKey(ps => ps.ProductId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ProductStock>()
            .HasOne(ps => ps.Store)
            .WithMany()
            .HasForeignKey(ps => ps.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<ProductStock>()
            .HasIndex(ps => new { ps.ProductId, ps.StoreId })
            .IsUnique();

            modelBuilder.Entity<ImportBatch>()
                .HasOne(b => b.Store)
                .WithMany()
                .HasForeignKey(b => b.StoreId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<ImportBatch>()
                .HasOne(b => b.User)
                .WithMany()
                .HasForeignKey(b => b.UserId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<ImportBatch>()
                .Property(b => b.FileName)
                .HasMaxLength(255);

            // The service asks "latest FileDate for this store"
            modelBuilder.Entity<ImportBatch>()
                .HasIndex(b => new { b.StoreId, b.FileDate });

            modelBuilder.Entity<Product>()
       .HasIndex(p => p.Name)
       .HasDatabaseName("IX_Products_Name_trgm")
       .HasMethod("gin")
       .HasOperators("gin_trgm_ops");

            modelBuilder.HasPostgresExtension("pg_trgm");

            

            modelBuilder.Entity<Product>()
                .HasIndex(p => p.Sku, "IX_Products_Sku")
                .IsUnique();

            modelBuilder.Entity<Product>()
                .HasIndex(p => p.Sku, "IX_Products_Sku_trgm")
                .HasMethod("gin")
                .HasOperators("gin_trgm_ops");

            modelBuilder.Entity<LowStockAlert>(alert =>
            {
                alert.HasOne(a => a.Product)
                    .WithMany()
                    .HasForeignKey(a => a.ProductId)
                    .OnDelete(DeleteBehavior.Cascade);

                alert.HasOne(a => a.Store)
                    .WithMany()
                    .HasForeignKey(a => a.StoreId)
                    .OnDelete(DeleteBehavior.Restrict);

                // At most ONE open alert per (product, store). A partial unique index: closed alerts are not counted.
                alert.HasIndex(a => new { a.ProductId, a.StoreId })
                    .IsUnique()
                    .HasFilter("\"ResolvedAt\" IS NULL");
            });

            modelBuilder.Entity<RefreshToken>(token =>
            {
                token.HasOne(t => t.User)
                    .WithMany()
                    .HasForeignKey(t => t.UserId)
                    .OnDelete(DeleteBehavior.Cascade);

                token.Property(t => t.TokenHash).HasMaxLength(64);   // hex of a SHA-256 hash

                // Lookup on every refresh, and a token must be unique.
                token.HasIndex(t => t.TokenHash).IsUnique();

                // Revoking a whole family touches all its rows.
                token.HasIndex(t => t.FamilyId);
            });
        }

            


}
