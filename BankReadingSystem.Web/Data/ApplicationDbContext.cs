using BankReadingSystem.Web.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace BankReadingSystem.Web.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Vendor> Vendors => Set<Vendor>();

    public DbSet<StatementUpload> StatementUploads => Set<StatementUpload>();

    public DbSet<Transaction> Transactions => Set<Transaction>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(u => u.FirstName).HasMaxLength(100).IsRequired();
            entity.Property(u => u.LastName).HasMaxLength(100).IsRequired();
            entity.Property(u => u.CreatedDate).HasDefaultValueSql("GETUTCDATE()");
        });

        builder.Entity<Vendor>(entity =>
        {
            entity.HasKey(v => v.VendorId);
            entity.HasIndex(v => v.AccountNumber).IsUnique();
            entity.Property(v => v.VendorName).HasMaxLength(200).IsRequired();
            entity.Property(v => v.AccountNumber).HasMaxLength(50).IsRequired();
            entity.Property(v => v.IFSCCode).HasMaxLength(20);
            entity.Property(v => v.AccountLast4Digits).HasMaxLength(4).IsRequired();
            entity.Property(v => v.CreatedDate).HasDefaultValueSql("GETUTCDATE()");
        });

        builder.Entity<StatementUpload>(entity =>
        {
            entity.HasKey(s => s.StatementUploadId);
            entity.Property(s => s.FileName).HasMaxLength(255).IsRequired();
            entity.Property(s => s.UploadedBy).HasMaxLength(256).IsRequired();
            entity.Property(s => s.UploadedDate).HasDefaultValueSql("GETUTCDATE()");
        });

        builder.Entity<Transaction>(entity =>
        {
            entity.HasKey(t => t.TransactionId);
            entity.Property(t => t.ReferenceNumber).HasMaxLength(100).IsRequired();
            entity.Property(t => t.Narration).HasMaxLength(1000).IsRequired();
            entity.Property(t => t.Mode).HasMaxLength(30).IsRequired();
            entity.Property(t => t.VendorDisplayName).HasMaxLength(200);
            entity.Property(t => t.DebitAmount).HasColumnType("decimal(18,2)");
            entity.Property(t => t.CreditAmount).HasColumnType("decimal(18,2)");
            entity.Property(t => t.Balance).HasColumnType("decimal(18,2)");
            entity.Property(t => t.CreatedDate).HasDefaultValueSql("GETUTCDATE()");

            entity.HasIndex(t => new
            {
                t.TransactionDate,
                t.ReferenceNumber,
                t.DebitAmount,
                t.CreditAmount
            });

            entity.HasOne(t => t.StatementUpload)
                .WithMany(s => s.Transactions)
                .HasForeignKey(t => t.StatementUploadId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(t => t.Vendor)
                .WithMany(v => v.Transactions)
                .HasForeignKey(t => t.VendorId)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }
}
