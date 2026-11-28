using Domain.RecurringPayments;
using Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.RecurringPayments;

internal sealed class RecurringPaymentConfiguration : IEntityTypeConfiguration<RecurringPayment>
{
    public void Configure(EntityTypeBuilder<RecurringPayment> builder)
    {
        builder.ToTable("recurring_payments");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.Name)
            .HasMaxLength(RecurringPaymentConstants.NameMaxLength)
            .IsRequired();

        builder.Property(r => r.Amount).HasColumnType("numeric(18,2)");

        builder.Property(r => r.PaymentMethod)
            .HasMaxLength(RecurringPaymentConstants.PaymentMethodMaxLength);

        builder.Property(r => r.Bank).HasMaxLength(RecurringPaymentConstants.BankMaxLength);
        builder.Property(r => r.Note).HasMaxLength(RecurringPaymentConstants.NoteMaxLength);
        builder.Property(r => r.StartPeriod).HasMaxLength(RecurringPaymentConstants.PeriodLength);
        builder.Property(r => r.SavingsBank).HasMaxLength(RecurringPaymentConstants.BankMaxLength);
        // Existing rows predate cycles and were all monthly.
        builder.Property(r => r.Cycle)
            .HasMaxLength(RecurringPaymentCycles.MaxLength)
            .IsRequired()
            .HasDefaultValue(RecurringPaymentCycles.Monthly);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(r => r.UserId);

        // Deleting the account keeps the item; it just falls back to the default account.
        builder.HasOne<Domain.Accounts.Account>()
            .WithMany()
            .HasForeignKey(r => r.AccountId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.Ignore(r => r.DomainEvents);
    }
}
