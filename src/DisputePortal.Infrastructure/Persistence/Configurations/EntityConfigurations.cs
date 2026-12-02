using DisputePortal.Domain.Accounts;
using DisputePortal.Domain.Customers;
using DisputePortal.Domain.Disputes;
using DisputePortal.Domain.Notifications;
using DisputePortal.Domain.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DisputePortal.Infrastructure.Persistence.Configurations;

// Ids are generated in the domain (UUIDv7), so EF must never treat them as store-generated.
// That also lets EF correctly classify new child entities (e.g. history rows) as Added.

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("Customers");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.FirstName).HasMaxLength(100).IsRequired();
        builder.Property(c => c.LastName).HasMaxLength(100).IsRequired();
        builder.Property(c => c.Email).HasMaxLength(256).IsRequired();
        builder.Property(c => c.PasswordHash).HasMaxLength(512).IsRequired();
        builder.HasIndex(c => c.Email).IsUnique();
    }
}

internal sealed class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        builder.ToTable("Accounts");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.AccountNumber).HasMaxLength(20).IsRequired();
        builder.Property(a => a.Name).HasMaxLength(100).IsRequired();
        builder.Property(a => a.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.Currency).HasMaxLength(3).IsFixedLength();
        builder.Ignore(a => a.MaskedAccountNumber);

        builder.HasIndex(a => a.AccountNumber).IsUnique();
        builder.HasIndex(a => a.CustomerId);
        builder.HasOne<Customer>().WithMany().HasForeignKey(a => a.CustomerId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class TransactionConfiguration : IEntityTypeConfiguration<Transaction>
{
    public void Configure(EntityTypeBuilder<Transaction> builder)
    {
        builder.ToTable("Transactions");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Reference).HasMaxLength(40).IsRequired();
        builder.Property(t => t.MerchantName).HasMaxLength(120).IsRequired();
        builder.Property(t => t.Description).HasMaxLength(250).IsRequired();
        builder.Property(t => t.Category).HasConversion<string>().HasMaxLength(30);
        builder.Property(t => t.Channel).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.Direction).HasConversion<string>().HasMaxLength(10);
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(10);
        builder.Property(t => t.Currency).HasMaxLength(3).IsFixedLength();
        builder.Property(t => t.CardLast4).HasMaxLength(4);

        builder.HasIndex(t => t.Reference).IsUnique();
        builder.HasIndex(t => new { t.AccountId, t.TransactionDate });
        builder.HasOne<Account>().WithMany().HasForeignKey(t => t.AccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class DisputeConfiguration : IEntityTypeConfiguration<Dispute>
{
    public void Configure(EntityTypeBuilder<Dispute> builder)
    {
        builder.ToTable("Disputes");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();
        builder.Property(d => d.Reference).HasMaxLength(20).IsRequired();
        builder.Property(d => d.Reason).HasConversion<string>().HasMaxLength(40);
        builder.Property(d => d.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(d => d.Description).HasMaxLength(Dispute.MaxDescriptionLength).IsRequired();
        builder.Property(d => d.ResolutionNote).HasMaxLength(Dispute.MaxNoteLength);
        builder.Property(d => d.Currency).HasMaxLength(3).IsFixedLength();
        builder.Property(d => d.Version).IsConcurrencyToken();

        builder.Ignore(d => d.DomainEvents);
        builder.Ignore(d => d.CanWithdraw);

        builder.HasIndex(d => d.Reference).IsUnique();
        builder.HasIndex(d => new { d.CustomerId, d.SubmittedAt });
        builder.HasIndex(d => new { d.Status, d.LastUpdatedAt });

        // Database-level guarantee of the business rule "at most one active dispute per transaction".
        builder.HasIndex(d => d.TransactionId)
            .IsUnique()
            .HasFilter($"\"Status\" <> '{nameof(DisputeStatus.Withdrawn)}'")
            .HasDatabaseName("UX_Disputes_TransactionId_Active");

        builder.HasOne<Customer>().WithMany().HasForeignKey(d => d.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Transaction>().WithMany().HasForeignKey(d => d.TransactionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Transaction>().WithMany().HasForeignKey(d => d.RefundTransactionId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(d => d.History)
            .WithOne()
            .HasForeignKey(h => h.DisputeId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(d => d.History).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class DisputeStatusChangeConfiguration : IEntityTypeConfiguration<DisputeStatusChange>
{
    public void Configure(EntityTypeBuilder<DisputeStatusChange> builder)
    {
        builder.ToTable("DisputeStatusHistory");
        builder.HasKey(h => h.Id);
        builder.Property(h => h.Id).ValueGeneratedNever();
        builder.Property(h => h.FromStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(h => h.ToStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(h => h.Actor).HasConversion<string>().HasMaxLength(20);
        builder.Property(h => h.Note).HasMaxLength(600).IsRequired();
        builder.HasIndex(h => new { h.DisputeId, h.OccurredAt });
    }
}

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notifications");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Id).ValueGeneratedNever();
        builder.Property(n => n.Title).HasMaxLength(150).IsRequired();
        builder.Property(n => n.Message).HasMaxLength(1000).IsRequired();
        builder.Property(n => n.DeliveryStatus).HasConversion<string>().HasMaxLength(10);
        builder.Property(n => n.LastDeliveryError).HasMaxLength(500);
        builder.Ignore(n => n.IsRead);

        builder.HasIndex(n => new { n.CustomerId, n.CreatedAt });
        builder.HasIndex(n => new { n.DeliveryStatus, n.CreatedAt });
        builder.HasOne<Customer>().WithMany().HasForeignKey(n => n.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Dispute>().WithMany().HasForeignKey(n => n.DisputeId).OnDelete(DeleteBehavior.Restrict);
    }
}
